// =====================================================
// In-memory 傳輸層範例 (SDK 2.0)
// =====================================================
// 
// 【傳輸機制】
// 使用 System.IO.Pipelines 在相同程序內連接 MCP Client 和 MCP Server。
// 所有數據在記憶體中傳遞，不透過網路進行通訊。
// 
// 【適用場景】
// - 單元測試：測試 MCP Server 工具邏輯
// - 整合測試：測試完整的 Client-Server 互動流程
// - 嵌入式應用程式：將 MCP Server 嵌入到更大的應用程式中
// 
// 【設定方式】
// ⚠️ In-memory 傳輸層不透過 IHost/WebApplication 配置。
//    需要在程式碼中手動建立並連接。
// 
// 【編譯方式】
// 此檔案為參考範例，不直接編譯執行。
// 請將相關程式碼複製到測試專案或應用程式中。
// 
// =====================================================

using ModelContextProtocol;
using ModelContextProtocol.Types;

// ====================================================================
// 範例 1: 單元測試 - 使用 xUnit/ NUnit 風格
// ====================================================================
/*
[Fact]
public async Task TestMcpServer_ListTools()
{
    // Arrange: 建立 in-memory transport (兩端共用同一個 Pipe)
    var serverTransport = new InMemoryHttpTransport.ServerEndpoint();
    var clientTransport = new InMemoryHttpTransport.ClientEndpoint(serverTransport);

    // 建立 Server 端選項
    var serverOptions = new McpServerOptions
    {
        Implementation = new()
        {
            Name = "TestServer",
            Version = "1.0.0"
        },
        Capabilities = new()
        {
            Tools = new() { ListChanged = true, Enable = true }
        }
    };

    // 建立 Client 端選項
    var clientOptions = new McpClientOptions
    {
        Server = new() { Name = "TestServer", Version = "1.0.0" }
    };

    // 建立 Server 和 Client
    await using var server = new McpServer(serverOptions, serverTransport);
    await using var client = new McpClient(clientOptions, clientTransport);

    // Act: 連接兩端
    await server.ConnectAsync();
    await client.ConnectAsync();

    // 列出工具
    var tools = await client.ListToolsAsync();

    // Assert
    Assert.True(tools.Count > 0, "Server should have at least one tool");
}
*/

// ====================================================================
// 範例 2: 嵌入式應用程式 - 完整 Client-Server 互動
// ====================================================================
/*
namespace MyMcpServer.Examples;

/// <summary>
/// MCP Server 嵌入服務
/// 將 MCP Server 作為應用程式內部組件運行
/// </summary>
public class EmbeddedMcpService : IAsyncDisposable
{
    private McpServer? _server;
    private readonly InMemoryHttpTransport.ServerEndpoint _serverTransport;

    public EmbeddedMcpService()
    {
        _serverTransport = new InMemoryHttpTransport.ServerEndpoint();
    }

    /// <summary>
    /// 初始化 MCP Server
    /// </summary>
    public async Task InitializeAsync()
    {
        var serverOptions = new McpServerOptions
        {
            Implementation = new()
            {
                Name = "EmbeddedMcpServer",
                Version = "1.0.0"
            },
            Capabilities = new()
            {
                Tools = new() { ListChanged = true, Enable = true }
            }
        };

        _server = new McpServer(serverOptions, _serverTransport);
        await _server.ConnectAsync();
    }

    /// <summary>
    /// 建立 Client 端點供外部使用
    /// </summary>
    public InMemoryHttpTransport.ClientEndpoint CreateClientEndpoint()
    {
        return new InMemoryHttpTransport.ClientEndpoint(_serverTransport);
    }

    /// <summary>
    /// 取得 IMcpContext 用於伺服器端操作
    /// </summary>
    public async ValueTask<IMcpContext?> GetServerContextAsync()
    {
        return _server?.CreateAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_server is not null)
        {
            await _server.DisposeAsync();
        }
    }
}

// 使用範例:
// var service = new EmbeddedMcpService();
// await service.InitializeAsync();
// 
// var clientTransport = service.CreateClientEndpoint();
// await using var client = new McpClient(
//     new McpClientOptions { Server = new() { Name = "Embedded", Version = "1.0" } },
//     clientTransport);
// await client.ConnectAsync();
// 
// var tools = await client.ListToolsAsync();
// Console.WriteLine($"Available tools: {tools.Count}");
*/

// ====================================================================
// 範例 3: 獨立測試程式 - 可直接執行的完整範例
// ====================================================================
/*
namespace MyMcpServer.Examples;

/// <summary>
/// In-memory 傳輸層獨立測試程式
/// 可作為獨立的 console 應用程式執行
/// </summary>
public static class InMemoryStandaloneExample
{
    public static async Task RunAsync()
    {
        Console.WriteLine("=== In-Memory Transport Standalone Example ===");
        Console.WriteLine();

        // Step 1: 建立共享的 transport (兩端共用同一個 Pipe)
        Console.WriteLine("[Step 1] Creating shared transport...");
        var serverTransport = new InMemoryHttpTransport.ServerEndpoint();
        var clientTransport = new InMemoryHttpTransport.ClientEndpoint(serverTransport);

        // Step 2: 設定 Server 選項
        Console.WriteLine("[Step 2] Configuring server options...");
        var serverOptions = new McpServerOptions
        {
            Implementation = new()
            {
                Name = "StandaloneServer",
                Version = "1.0.0"
            },
            Capabilities = new()
            {
                Tools = new() { ListChanged = true, Enable = true }
            }
        };

        // Step 3: 設定 Client 選項
        Console.WriteLine("[Step 3] Configuring client options...");
        var clientOptions = new McpClientOptions
        {
            Server = new() { Name = "StandaloneServer", Version = "1.0.0" }
        };

        // Step 4: 建立並連接兩端
        Console.WriteLine("[Step 4] Creating and connecting server and client...");
        await using var server = new McpServer(serverOptions, serverTransport);
        await using var client = new McpClient(clientOptions, clientTransport);

        await server.ConnectAsync();
        await client.ConnectAsync();
        Console.WriteLine("[Connected] Server and Client are now connected!");
        Console.WriteLine();

        // Step 5: 測試工具列表
        Console.WriteLine("[Step 5] Listing available tools...");
        var tools = await client.ListToolsAsync();
        Console.WriteLine($"Found {tools.Count} tools:");
        foreach (var tool in tools)
        {
            Console.WriteLine($"  - {tool.Name}: {tool.Description}");
        }
        Console.WriteLine();

        // Step 6: 測試工具呼叫
        if (tools.Count > 0)
        {
            var firstTool = tools[0];
            Console.WriteLine($"[Step 6] Calling tool: {firstTool.Name}");
            
            var result = await client.CallToolAsync(
                firstTool.Name,
                new Dictionary<string, object>() // 根據工具需求傳入參數
            );

            Console.WriteLine($"Result: {result}");
        }

        Console.WriteLine();
        Console.WriteLine("=== Test Complete ===");
    }
}
*/

// ====================================================================
// 範例 4: Web Application 中嵌入 MCP Server
// ====================================================================
/*
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

// 在 ASP.NET Core 應用程式中嵌入 MCP Server
var builder = WebApplication.CreateBuilder(args);

// 註冊嵌入式 MCP 服務
builder.Services.AddSingleton<EmbeddedMcpService>();

var app = builder.Build();

// 注入並初始化
app.MapPost("/mcp/init", async (EmbeddedMcpService service) =>
{
    await service.InitializeAsync();
    return Results.Ok(new { message = "MCP Server initialized" });
});

// WebSocket 端點：將 in-memory transport 橋接到 WebSocket
app.MapWebSocket("/mcp/ws", async (HttpContext ctx) =>
{
    var service = ctx.RequestServices.GetRequiredService<EmbeddedMcpService>();
    var clientEndpoint = service.CreateClientEndpoint();
    
    await using var client = new McpClient(
        new McpClientOptions { Server = new() { Name = "WebServer", Version = "1.0" } },
        clientEndpoint);
    
    await client.ConnectAsync();
    
    // 將 WebSocket 與 MCP Client 連接
    // (需要實作自訂的 WebSocketTransport 適配器)
});

await app.RunAsync();
*/

// ====================================================================
// InMemoryHttpTransport 屬性說明
// ====================================================================
/*
InMemoryHttpTransport.ServerEndpoint:
  - ServerEndpoint(): 建立新的伺服器端點
  - 用於 McpServer 建構函數
  
InMemoryHttpTransport.ClientEndpoint:
  - ClientEndpoint(ServerEndpoint serverEndpoint): 建立與伺服器連接的客戶端點
  - 用於 McpClient 建構函數

McpServerOptions:
  - Implementation: 伺服器實作資訊 (Name, Version)
  - Capabilities: 伺服器能力設定 (Tools, Resources, Prompts 等)
  
McpClientOptions:
  - Server: 目標伺服器資訊 (Name, Version)
*/