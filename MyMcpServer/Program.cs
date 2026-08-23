using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.AspNetCore;
using MyMcpServer.Config;
using MyMcpServer.Extensions;
using MyMcpServer.Tools;

// =====================================================
// MCP Server - 傳輸層設定範例 (SDK 2.0)
// =====================================================
// 
// 【SDK 2.0 傳輸層 API 正確呼叫順序】
//
// Stdio 傳輸層:
//   var hostBuilder = Host.CreateDefaultBuilder(args);
//   hostBuilder.ConfigureServices(services =>
//   {
//       var mcpBuilder = services.AddMcpServer()
//           .WithStdioServerTransport();
//       mcpBuilder.WithTools<MyTool>();
//   });
//   var app = hostBuilder.Build();
//   await app.RunAsync();
//
// HTTP 傳輸層 (Streamable HTTP / SSE):
//   var builder = WebApplication.CreateBuilder(args);
//   var mcpBuilder = builder.Services.AddMcpServer()
//       .WithHttpTransport(options => { options.Stateless = true; });
//   mcpBuilder.WithTools<MyTool>();
//   var app = builder.Build();
//   app.MapMcp("/mcp");
//   await app.RunAsync();
//
// In-memory 傳輸層 (測試用):
//   var serverTransport = new InMemoryHttpTransport.ServerEndpoint();
//   var clientTransport = new InMemoryHttpTransport.ClientEndpoint(serverTransport);
//   await using var server = new McpServer(new McpServerOptions(), serverTransport);
//   await using var client = new McpClient(new McpClientOptions(), clientTransport);
//   await server.ConnectAsync();
//   await client.ConnectAsync();
//
// 【配置方式】透過 appsettings.json 或環境變數設定 Transport.Type
//      - "Stdio"                     → 標準輸入輸出 (預設)
//      - "StreamableHttpStateless" → Streamable HTTP 無狀態模式 (SDK 2.0 推薦)
//      - "StreamableHttpStateful"     → Streamable HTTP 有狀態模式
//      - "Sse"                       → SSE 傳輸層 (傳統, 已淘汰)
//      - "InMemory"                  → In-memory 傳輸層 (僅測試用)
//
// 【命令行覆蓋】--transport=Stdio | --transport=StreamableHttpStateless | ...
// 【環境變數覆蓋】MCP_TRANSPORT=Stdio
//
// =========================================================

// 載入配置
var transportConfig = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: true)
    .Build()
    .GetSection("Transport").Get<TransportConfig>() ?? new();

// 覆蓋:環境變數
var envTransport = Environment.GetEnvironmentVariable("MCP_TRANSPORT");
if (!string.IsNullOrEmpty(envTransport) && Enum.TryParse<TransportType>(envTransport, true, out var envType))
{
    transportConfig.Type = envType;
}

// 覆蓋:命令行參數
if (Args().Length > 0)
{
    var transportArg = Args().FirstOrDefault(a => a.StartsWith("--transport", StringComparison.OrdinalIgnoreCase));
    if (!string.IsNullOrEmpty(transportArg))
    {
        var value = transportArg.Split('=', 2);
        if (value.Length == 2 && Enum.TryParse<TransportType>(value[1], true, out var cmdType))
        {
            transportConfig.Type = cmdType;
        }
    }
}

string[] Args() => Environment.GetCommandLineArgs();

// =========================================================
// 根據傳輸層類型選擇不同的 Host 建構模式
// =========================================================
switch (transportConfig.Type)
{
    case TransportType.Stdio:
        await RunWithStdio(transportConfig);
        break;

    case TransportType.StreamableHttpStateless:
    case TransportType.StreamableHttpStateful:
    case TransportType.Sse:
        await RunWithHttp(transportConfig);
        break;

    default:
        Console.Error.WriteLine($"Unknown transport type: {transportConfig.Type}. Using Stdio.");
        await RunWithStdio(transportConfig);
        break;
}

// =================================================================
// 【模式 A】Stdio 傳輸層
// =================================================================
// 【傳輸機制】標準輸入/輸出串流
// 【適用場景】本地整合，子程序通訊
// 【SDK 2.0 API】
//   Host.CreateDefaultBuilder(args)
//     .ConfigureServices(services =>
//     {
//         services.AddMcpServer()
//             .WithStdioServerTransport()
//             .WithTools<MyTool>();
//     });
async Task RunWithStdio(TransportConfig config)
{
    // 使用 stderr 輸出啟動訊息 (不能污染 stdout，因為 Stdio 傳輸層使用 stdout 傳送 JSON-RPC)
    Console.Error.WriteLine("[Transport] Using Stdio (standard input/output stream transport)");

    var hostBuilder = Host.CreateDefaultBuilder(args: Args());

    // 【關鍵修復】完全移除 Console Logger，避免污染 stdout
    // Stdio 傳輸層使用 stdin/stdout 進行 JSON-RPC 通訊，
    // 若日誌輸出到 stdout，會被誤認為是 JSON-RPC 數據而報錯。
    // 解決方式: ClearProviders() 移除所有日誌提供者，不使用 Console Logger。
    hostBuilder.ConfigureLogging(logging =>
      {
        logging.ClearProviders();
         // 不移除任何日誌提供者 → stdout 保持乾淨，僅輸出 JSON-RPC 數據
      });

     // 1. 設定 Stdio 傳輸層 → 取得 IMcpServerBuilder
    var mcpBuilder = hostBuilder
         .ConfigureServices(services =>
         {
            var builder = services.AddMcpServer()
                 .WithStdioServerTransport();

             // 2. 註冊工具到 MCP Server
            builder.WithTools<RandomNumberTools>()
                 .WithTools<StockInfoTools>();

             // 3. 註冊其他服務
            services.AddScoped<HttpClient>(sp =>
             {
                var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
                httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("MyMcpServer/1.0.0");
                return httpClient;
             });
         });

     // 4. 建構並執行
    var app = hostBuilder.Build();
    await app.RunAsync();
}

// =================================================================
// 【模式 B】HTTP 傳輸層 (Streamable HTTP / SSE)
// =================================================================
// 【傳輸機制】HTTP 雙向串流通訊
// 【適用場景】遠端伺服器部署，跨網路邊界通訊
// 【SDK 2.0 API】
//   WebApplication.CreateBuilder(args);
//   services.AddMcpServer()
//     .WithHttpTransport(options => { options.Stateless = true/false; })
//     .WithTools<MyTool>();
//   app.MapMcp("/mcp");
async Task RunWithHttp(TransportConfig config)
{
    var builder = WebApplication.CreateBuilder(args: Args());

    // 1. 設定 HTTP 傳輸層 → 取得 IMcpServerBuilder
    var mcpBuilder = builder.Services.AddMcpServer()
        .WithHttpTransport(options =>
        {
            switch (config.Type)
            {
                 case TransportType.StreamableHttpStateless:
                    options.Stateless = true;
                    Console.Error.WriteLine("[Transport] Using Streamable HTTP (stateless mode)");
                    break;

                 case TransportType.StreamableHttpStateful:
                    options.Stateless = false;
#pragma warning disable MCP9006 // 舊版 API
                    options.IdleTimeout = TimeSpan.FromSeconds(config.Http?.IdleTimeoutSeconds ?? 300);
                    options.MaxIdleSessionCount = config.Http?.MaxIdleSessionCount ?? 1024;
                    options.PerSessionExecutionContext = config.Http?.PerSessionExecutionContext ?? true;
#pragma warning restore MCP9006
                    Console.Error.WriteLine("[Transport] Using Streamable HTTP (stateful mode)");
                    break;

                 case TransportType.Sse:
                    options.Stateless = false;
#pragma warning disable MCP9004, MCP9006 // 舊版 API
                    options.EnableLegacySse = true;
                    options.IdleTimeout = TimeSpan.FromSeconds(config.Http?.IdleTimeoutSeconds ?? 300);
                    options.MaxIdleSessionCount = config.Http?.MaxIdleSessionCount ?? 1024;
#pragma warning restore MCP9004, MCP9006
                    Console.Error.WriteLine("[Transport] Using SSE (legacy mode) - Consider migrating to Streamable HTTP");
                    break;
            }
        });

    // 2. 註冊工具到 MCP Server
    mcpBuilder
        .WithTools<RandomNumberTools>()
        .WithTools<StockInfoTools>();

    // 3. 註冊其他服務
    builder.Services.AddScoped<HttpClient>(sp =>
    {
        var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("MyMcpServer/1.0.0");
        return httpClient;
    });

    // 4. 建構應用程式
    var app = builder.Build();

    // 5. 註冊 MCP HTTP 路由端點
    var route = config.Http?.Route ?? "/mcp";
    app.MapMcp(route);
    Console.Error.WriteLine($"[Transport] MCP HTTP endpoint registered at: {route}");

    await app.RunAsync();
}

// =================================================================
// 【模式 C】In-memory 傳輸層說明
// =================================================================
// ⚠️ In-memory 傳輸層不透過 IHost/WebApplication 設定。
//    請參考 Examples/InMemoryExample.cs 取得完整範例程式碼。
//    此傳輸層僅用於單元測試、整合測試或嵌入式場景。
// =================================================================
