using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;
using MyMcpServer.Config;

namespace MyMcpServer.Extensions;

/// <summary>
/// MCP 傳輸層擴展方法
/// 
/// 依據 MCP C# SDK 2.0 文件，提供所有傳輸層的設定方式：
/// 1. Stdio - 標準輸入/輸出串流 (本地整合)
/// 2. Streamable HTTP (stateless) - 無狀態 HTTP 雙向串流
/// 3. Streamable HTTP (stateful) - 有狀態 HTTP 雙向串流
/// 4. SSE (legacy) - 伺服器推送事件 (遺留模式)
/// 5. In-memory - 記憶體 Pipe 傳輸 (測試/嵌入式)
/// 
/// 【SDK 2.0 API 結構說明】
/// 
/// MCP C# SDK 2.0 的傳輸層分為兩個套件：
/// 
/// ModelContextProtocol (核心套件):
///   - services.AddMcpServer().WithStdioServerTransport() → Stdio 傳輸層
///   - InMemoryHttpTransport → 記憶體傳輸層 (直接使用，不透過 DI)
/// 
/// ModelContextProtocol.AspNetCore (AspNetCore 套件):
///   - services.AddMcpServer().WithHttpTransport(options => { ... }) → HTTP 傳輸層
///   - app.MapMcp(route) → 在 Program.cs 中註冊 HTTP 端點路由
///   
/// HttpServerTransportOptions 屬性 (SDK 2.0):
///   - Stateless: true=無狀態, false=有狀態 (預設 false)
///   - IdleTimeout: Session 閒置超時時間 (預設 5 分鐘) [已標記為舊版]
///   - MaxIdleSessionCount: 最大閒置 session 數量 (預設 1024) [已標記為舊版]
///   - EnableLegacySse: true=啟用 SSE 遺留端點 (預設 false) [已標記為舊版]
///   - EventStreamStore: 事件串流儲存 (用於重連恢復)
///   - SessionMigrationHandler: Session 遷移處理器 (用於跨實例遷移)
///   - PerSessionExecutionContext: 是否使用單一執行內容 (預設 true) [已標記為舊版]
///   - ConfigureSessionOptions: 每 session 的 McpServerOptions 配置回調
///   - RunSessionHandler: 手動運行 session 的回調
///   - TimeProvider: 時間提供者 (用於測試)
/// </summary>
public static class TransportExtensions
{
	#region 一般傳輸層選擇方法

	/// <summary>
	/// 根據配置自動選擇並設定適當的傳輸層
	/// 
	/// 優先級: 命令行參數 > 環境變數 > 設定檔 > 預設值
	/// </summary>
	public static IMcpServerBuilder WithConfiguredTransport(
		this IServiceCollection services,
		TransportConfig config,
		string[]? args = null)
	{
		// 覆蓋：環境變數
		var envTransport = Environment.GetEnvironmentVariable("MCP_TRANSPORT");
		if (!string.IsNullOrEmpty(envTransport))
		{
			if (Enum.TryParse<TransportType>(envTransport, true, out var envType))
			{
				config.Type = envType;
			}
		}

		// 覆蓋：命令行參數
		if (args != null)
		{
			var transportArg = args.FirstOrDefault(a => a.StartsWith("--transport", StringComparison.OrdinalIgnoreCase));
			if (!string.IsNullOrEmpty(transportArg))
			{
				var value = transportArg.Split('=', 2);
				if (value.Length == 2 && Enum.TryParse<TransportType>(value[1], true, out var cmdType))
				{
					config.Type = cmdType;
				}
			}
		}

		// 根據類型選擇傳輸層並回傳 IMcpServerBuilder 以便串接工具註冊
		return config.Type switch
		{
			TransportType.Stdio => services.WithStdioTransport(config.Stdio),
			TransportType.StreamableHttpStateless => services.WithStreamableHttpTransport(stateless: true, config.Http),
			TransportType.StreamableHttpStateful => services.WithStreamableHttpTransport(stateless: false, config.Http),
			TransportType.Sse => services.WithSseTransport(config.Http),
			TransportType.InMemory => throw new NotSupportedException(
				"In-memory transport must be configured manually in code. See InMemoryExample.cs for details."),
			_ => services.WithStdioTransport(config.Stdio)
		};
	}

	#endregion

	#region Stdio 傳輸層

	/// <summary>
	/// 設定標準輸入/輸出串流傳輸層 (Stdio)
	/// 
	/// 【傳輸機制說明】
	/// 使用標準輸入(StreamIn)和標準輸出(StreamOut)進行JSON-RPC通訊。
	/// Client將MCP Server啟動為子程序，透過stdin/stdout建立雙向通訊管道。
	/// 
	/// 【適用場景】
	/// - 本地整合：MCP Server作為Client的子程序運行
	/// - 最常見的部署模式，適合大多數桌面應用程式和IDE整合
	/// - 支援完整的Server-to-Client請求和通知
	/// 
	/// 【協議行為】
	/// - 啟動時自動向Client發送初始能力資訊
	/// - 透過JSON-RPC 2.0格式在stdin/stdout上交換消息
	/// - Server可主動發送通知給Client
	/// 
	/// 【SDK 2.0 API】
	/// services.AddMcpServer().WithStdioServerTransport();
	/// 
	/// 【使用範例】
	/// var mcpBuilder = services.WithStdioTransport();
	/// mcpBuilder.WithToolsFrom<MyTools>();
	/// </summary>
	public static IMcpServerBuilder WithStdioTransport(
		this IServiceCollection services,
		StdioTransportConfig? config = null)
	{
		config ??= new StdioTransportConfig();

		// 註冊Stdio傳輸層並回傳 IMcpServerBuilder
		var mcpBuilder = services.AddMcpServer()
			.WithStdioServerTransport();

		System.Console.WriteLine("[Transport] Using Stdio (standard input/output stream transport)");

		return mcpBuilder;
	}

	#endregion

	#region Streamable HTTP 傳輸層

	/// <summary>
	/// 設定Streamable HTTP傳輸層
	/// 
	/// 【傳輸機制說明】
	/// 使用HTTP協議進行雙向JSON-RPC通訊，支援兩種模式：
	/// 
	/// 無狀態模式 (stateless=true)：
	///   - 不分配Mcp-Session-Id標頭
	///   - 每個請求獨立處理，不追蹤session狀態
	///   - 簡化部署，支援水平擴展和負載平衡
	///   - 不支援Server-to-Client請求、非預期通知、資源訂閱
	/// 
	/// 有狀態模式 (stateless=false)：
	///   - 分配並追蹤Mcp-Session-Id
	///   - 支援Server-to-Client請求和通知
	///   - 支援資源訂閱功能
	///   - 需要記憶體中追蹤session，不適合水平擴展
	/// 
	/// 【適用場景】
	/// - 遠端伺服器部署：MCP Server作為獨立的HTTP服務運行
	/// - 需要跨網路邊界通訊
	/// - 需要與多個Client同時連接
	/// 
	/// 【協議行為】
	/// POST {route} - Client-to-Server請求端點
	///   - Accept: text/event-stream → 回應JSON串流
	///   - Accept: application/json → 回應單次JSON-RPC消息
	///   - Protocol: json-rpc-2.0 → 回應JSON串流 (強制)
	///   - 支援Transfer-Encoding: chunked進行雙向串流通訊
	/// 
	/// GET {route} - 存活檢查端點 (Health Check)
	///   - Client應每60秒發送一次GET請求以保持session活躍
	///   - 有狀態模式下：清理過期session並返回空HTTP回應體
	///   - 無狀態模式下：返回200 OK，無需session追蹤
	/// 
	/// DELETE {route} - Session清理端點 (僅有狀態模式)
	///   - 用於關閉session並釋放伺服器資源
	///   - 需要Mcp-Session-Id標頭來識別要刪除的session
	///   - 成功返回222 No Content，無Mcp-Session-Id返回431 Session Missing
	/// 
	/// 【SDK 2.0 API】
	/// services.AddMcpServer()
	///   .WithHttpTransport(options =>
	///   {
	///       options.Stateless = true; // 或 false 為有狀態模式
	///   });
	/// 
	/// app.MapMcp("/mcp"); // 在 Build() 之後註冊路由
	/// 
	/// 【使用範例】
	/// // 無狀態模式 (推薦用於生產環境)
	/// var mcpBuilder = services.WithStreamableHttpTransport(stateless: true);
	/// mcpBuilder.WithToolsFrom<MyTools>();
	/// 
	/// // 有狀態模式 (需要Server-to-Client功能)
	/// var mcpBuilder = services.WithStreamableHttpTransport(stateless: false);
	/// mcpBuilder.WithToolsFrom<MyTools>();
	/// </summary>
	public static IMcpServerBuilder WithStreamableHttpTransport(
		this IServiceCollection services,
		bool stateless,
		HttpTransportConfig? config = null)
	{
		config ??= new HttpTransportConfig();

#pragma warning disable MCP9006 // IdleTimeout/MaxIdleSessionCount/PerSessionExecutionContext 已標記為舊版
		// 註冊Streamable HTTP傳輸層並回傳 IMcpServerBuilder
		var mcpBuilder = services.AddMcpServer()
			.WithHttpTransport(options =>
			{
				options.Stateless = stateless;
				options.IdleTimeout = TimeSpan.FromSeconds(config.IdleTimeoutSeconds);
				options.MaxIdleSessionCount = config.MaxIdleSessionCount;
				options.PerSessionExecutionContext = config.PerSessionExecutionContext;

				// 如果需要 EventStreamStore，在此註冊對應服務
				if (!string.IsNullOrEmpty(config.EventStreamStoreType))
				{
					// 注意：實際使用需要實作 ISseEventStreamStore 介面
					// options.EventStreamStore = new MemoryEventStreamStore();
				}
			});
#pragma warning restore MCP9006

		System.Console.WriteLine($"[Transport] Using Streamable HTTP ({(stateless ? "stateless" : "stateful")} mode)");

		return mcpBuilder;
	}

	#endregion

	#region SSE 傳輸層 (遺留模式)

	/// <summary>
	/// 設定SSE (Server-Sent Events)傳輸層 [遺留模式]
	/// 
	/// 【傳輸機制說明】
	/// 使用單向Server-to-Client的Server-Sent Events串流進行通訊。
	/// Client-to-Server請求透過獨立的HTTP端點發送。
	/// 
	/// ⚠️ 已標記為舊版：新實作建議使用Streamable HTTP傳輸層，
	/// 因為它更高效且支援更豐富的機能。
	/// 
	/// 【適用場景】
	/// - 需要與舊版Client兼容
	/// - 瀏覽器端整合 (SSE是瀏覽器原生支援的技術)
	/// - 需要單向推送通知的場景
	/// 
	/// 【協議行為】
	/// GET /sse?session_id={id} - 建立SSE串流連接
	///   - 返回text/event-stream格式的Server-Sent Events
	///   - 發送初始能力資訊和後續的通知
	///   - 需要Client提供session_id參數來識別session
	/// 
	/// POST /message - Client-to-Server請求端點
	///   - 發送JSON-RPC請求給伺服器
	///   - 需要x-session-id標頭來關聯到正確的session
	///   - 返回HTTP 200 OK回應
	/// 
	/// 【重要限制】
	/// - SSE總是需要有狀態模式 (追蹤Mcp-Session-Id)
	/// - 不支援水平擴展 (session綁定到特定伺服器實例)
	/// - 需要 ISseEventStreamStore 來存儲SSE事件
	/// 
	/// 【SDK 2.0 API】
	/// services.AddMcpServer()
	///   .WithHttpTransport(options =>
	///   {
	///       options.EnableLegacySse = true;
	///       options.Stateless = false; // SSE 必須是有狀態的
	///   });
	/// 
	/// app.MapMcp("/mcp"); // 也會自動註冊 /sse 和 /message 端點
	/// </summary>
	public static IMcpServerBuilder WithSseTransport(
		this IServiceCollection services,
		HttpTransportConfig? config = null)
	{
		config ??= new HttpTransportConfig();

#pragma warning disable MCP9004 // EnableLegacySse 已標記為舊版
#pragma warning disable MCP9006 // IdleTimeout/MaxIdleSessionCount 已標記為舊版
		// SSE總是需要有狀態模式，並啟用EnableLegacySse
		var mcpBuilder = services.AddMcpServer()
			.WithHttpTransport(options =>
			{
				options.Stateless = false;
				options.EnableLegacySse = true; // 注意：此屬性已標記為 [Obsolete]
				options.IdleTimeout = TimeSpan.FromSeconds(config.IdleTimeoutSeconds);
				options.MaxIdleSessionCount = config.MaxIdleSessionCount;
			});
#pragma warning restore MCP9004, MCP9006

		System.Console.WriteLine("[Transport] Using SSE (legacy mode) - Consider migrating to Streamable HTTP");

		return mcpBuilder;
	}

	#endregion

	#region In-memory 傳輸層說明

	/// <summary>
	/// In-memory 記憶體傳輸層說明
	/// 
	/// 【傳輸機制說明】
	/// 使用 System.IO.Pipelines 在相同程序內連接 MCP Client 和 MCP Server。
	/// 所有數據在記憶體中傳遞，不透過網路進行通訊。
	/// 
	/// 【適用場景】
	/// - 測試場景：單元測試、整合測試
	/// - 嵌入MCP Server到更大的應用程式
	/// - 需要最高效能的本地通訊
	/// 
	/// 【協議行為】
	/// - 使用Pipe在Client和Server之間傳遞JSON-RPC消息
	/// - 無需網路堆疊，所有通訊在記憶體中完成
	/// - 支援完整的雙向通訊 (請求、回覆、通知)
	/// 
	/// 【重要注意事項】
	/// - In-memory傳輸層不透過IServiceCollection設定
	/// - 需要在應用程式碼中手動建立 McpServer 並連接
	/// - 適合測試和嵌入式場景，不適合獨立部署
	/// 
	/// 【使用範例 - 測試場景】
	/// [Fact]
	/// public async Task TestMcpServer()
	/// {
	///     // 建立 in-memory transport (兩端共用同一個 Pipe)
	///     var serverTransport = new InMemoryHttpTransport.ServerEndpoint();
	///     var clientTransport = new InMemoryHttpTransport.ClientEndpoint(serverTransport);
	///     
	///     // 建立 Server 端
	///     var serverOptions = new McpServerOptions
	///     {
	///         Capabilities = new()
	///         {
	///             Tools = new() { ListChanged = true, Enable = true }
	///         }
	///     };
	///     
	///     await using var server = new McpServer(serverOptions, serverTransport);
	///     
	///     // 建立 Client 端
	///     await using var client = new McpClient(
	///         new McpClientOptions
	///         {
	///             Server = new() { Name = "test-server", Version = "1.0" }
	///         },
	///         clientTransport);
	///     
	///     // 連接 Client 和 Server
	///     await server.ConnectAsync();
	///     await client.ConnectAsync();
	///     
	///     // 測試工具呼叫
	///     var result = await client.ListToolsAsync();
	///     Assert.True(result.Count > 0);
	/// }
	/// 
	/// 【使用範例 - 嵌入應用程式】
	/// public class MyApplication
	/// {
	///     private McpServer? _mcpServer;
	///     private InMemoryHttpTransport.ServerEndpoint? _serverTransport;
	///     
	///     public async Task InitializeMcpServer()
	///     {
	///         _serverTransport = new InMemoryHttpTransport.ServerEndpoint();
	///         
	///         var serverOptions = new McpServerOptions
	///         {
	///             Capabilities = new()
	///             {
	///                 Tools = new() { ListChanged = true, Enable = true }
	///             }
	///         };
	///         
	///         _mcpServer = new McpServer(serverOptions, _serverTransport);
	///         await _mcpServer.ConnectAsync();
	///     }
	///     
	///     public IMcpContext CreateMcpContext()
	///     {
	///         return _mcpServer?.CreateAsync() ?? 
	///             throw new InvalidOperationException("MCP Server not initialized");
	///     }
	///     
	///     public InMemoryHttpTransport.ClientEndpoint CreateClientEndpoint() 
	///         => new(_serverTransport!);
	/// }
	/// </summary>
	// 注意：In-memory 傳輸層不透過 IServiceCollection 設定
	// 請參考上述範例直接在程式碼中使用。

	#endregion
}