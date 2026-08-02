# MCP Server (C# SDK 2.0)

此 MCP Server 專案使用 **ModelContextProtocol C# SDK 2.0** 建構，支援所有傳輸層機制。

## 支持的傳輸層

| 傳輸層 | 類型 | 適用場景 | SDK API |
|--------|------|---------|---------|
| **Stdio** | `TransportType.Stdio` | 本地整合，子程序通訊 | `WithStdioServerTransport()` |
| **Streamable HTTP (無狀態)** | `TransportType.StreamableHttpStateless` | 遠端部署，REST API | `WithHttpTransport(opts => { opts.Stateless = true; })` |
| **Streamable HTTP (有狀態)** | `TransportType.StreamableHttpStateful` | 遠端部署，持續會話 | `WithHttpTransport(opts => { opts.Stateless = false; })` |
| **SSE** | `TransportType.Sse` | 傳統 SSE 流式傳輸 (已淘汰) | `WithHttpTransport(opts => { opts.EnableLegacySse = true; })` |
| **In-Memory** | `TransportType.InMemory` | 測試用，記憶體 Pipe | `new InMemoryHttpTransport.ServerEndpoint()` |

---

## 快速開始

### 1. 安裝 prerequisites

```bash
# 需要 .NET 10.0 SDK
dotnet --version
```

### 2. 編譯專案

```bash
cd MyMcpServer
dotnet build
```

### 3. 執行方式

```bash
# 預設使用 Stdio 傳輸層
dotnet run

# 指定傳輸層
dotnet run --transport=StreamableHttpStateless
dotnet run --transport=Sse
```

---

## 傳輸層設定方式

### 方式一：appsettings.json (推薦)

```json
{
   "Transport": {
     "Type": "Stdio",
     "Http": {
       "Route": "/mcp",
       "IdleTimeoutSeconds": 300,
       "MaxIdleSessionCount": 1024,
       "PerSessionExecutionContext": true
     }
   }
}
```

### 方式二：環境變數

```bash
# macOS / Linux
export MCP_TRANSPORT=Stdio
export MCP_HTTP_ROUTE=/mcp
export MCP_HTTP_IDLE_TIMEOUT_SECONDS=300

# Windows
set MCP_TRANSPORT=StreamableHttpStateless
set MCP_HTTP_ROUTE=/mcp
```

### 方式三：命令行參數

```bash
dotnet run --transport=StreamableHttpStateless
```

### 優先級 (高到低)

1. 環境變數 (`MCP_TRANSPORT`)
2. 命令行參數 (`--transport=`)
3. `appsettings.json`
4. 預設值 (`Stdio`)

---

## 各傳輸層詳細設定

### A. Stdio 傳輸層

**傳輸機制:** 標準輸入/輸出串流 (stdin/stdout)  
**適用場景:** AI 編輯器整合、子程序通訊

#### SDK 2.0 程式碼模式

```csharp
var hostBuilder = Host.CreateDefaultBuilder(args);

// 1. 設定 Stdio 傳輸層 → 取得 IMcpServerBuilder
var mcpBuilder = hostBuilder
    .ConfigureServices(services =>
    {
        var builder = services.AddMcpServer()
            .WithStdioServerTransport();

        // 2. 註冊工具
        builder.WithTools<MyToolClass>();
    });

// 3. 建構並執行
var app = hostBuilder.Build();
await app.RunAsync();
```

#### IMcpServerBuilder API

```csharp
// 註冊工具
mcpBuilder.WithTools<MyToolClass>();

// 自訂 Server 選項
services.AddMcpServer(options =>
{
    options.Implementation.Name = "MyServer";
    options.Implementation.Version = "1.0.0";
    options.Capabilities.Tools.ListChanged = true;
});

// 設定 Logging (推薦)
services.AddLogging(builder => builder.AddConsole());
```

#### VS Code 配置

```json
{
   "servers": {
     "MyMcpServer": {
       "type": "stdio",
       "command": "dotnet",
       "args": [
         "run",
         "--project",
         "/path/to/MyMcpServer"
       ]
     }
   }
}
```

#### NuGet 套件配置

```json
{
   "servers": {
     "MyMcpServer": {
       "type": "stdio",
       "command": "dnx",
       "args": [
         "SampleMcpServer",
         "--version",
         "0.1.0-beta",
         "--yes"
       ]
     }
   }
}
```

---

### B. Streamable HTTP 傳輸層 (SDK 2.0 推薦)

**傳輸機制:** HTTP POST + multipart/form-data 請求  
**適用場景:** 遠端部署、跨網路邊界通訊  
**規格參考:** [MCP Spec §3.4](https://spec.modelcontextprotocol.io/specification/2025-06-18/basic/transports/#streamable-http)

#### B-1. 無狀態模式 (Stateless)

**特點:** 每次請求獨立處理，不保存會話狀態

```csharp
var builder = WebApplication.CreateBuilder(args);

// 1. 設定 Streamable HTTP (無狀態)
var mcpBuilder = builder.Services.AddMcpServer()
    .WithHttpTransport(options =>
    {
        options.Stateless = true; // ← 無狀態模式
    });

// 2. 註冊工具
mcpBuilder.WithTools<MyToolClass>();

// 3. 建構並映射路由
var app = builder.Build();
app.MapMcp("/mcp"); // HTTP POST → http://host:port/mcp
await app.RunAsync();
```

**appsettings.json:**
```json
{
   "Transport": {
     "Type": "StreamableHttpStateless"
   }
}
```

**客戶端呼叫方式:**
```bash
# 列出工具
curl -X POST http://localhost:5000/mcp \
  -H "Content-Type: application/json" \
  -d '{
     "jsonrpc": "2.0",
     "method": "tools/list",
     "params": {},
     "id": 1
   }'

# 呼叫工具
curl -X POST http://localhost:5000/mcp \
  -H "Content-Type: application/json" \
  -d '{
     "jsonrpc": "2.0",
     "method": "tools/call",
     "params": {
       "name": "get_random_number",
       "arguments": { "min": 1, "max": 100 }
     },
     "id": 2
   }'
```

#### B-2. 有狀態模式 (Stateful)

**特點:** 保持會話狀態，支援長連接

```csharp
var builder = WebApplication.CreateBuilder(args);

// 1. 設定 Streamable HTTP (有狀態)
var mcpBuilder = builder.Services.AddMcpServer()
    .WithHttpTransport(options =>
    {
        options.Stateless = false; // ← 有狀態模式

        #pragma warning disable MCP9006
        options.IdleTimeout = TimeSpan.FromSeconds(300);      // 空閒逾時: 5 分鐘
        options.MaxIdleSessionCount = 1024;                  // 最大空閒會話數
        options.PerSessionExecutionContext = true;           // 每會話獨立的 Execution Context
        #pragma warning restore MCP9006
    });

// 2. 註冊工具
mcpBuilder.WithTools<MyToolClass>();

// 3. 建構並映射路由
var app = builder.Build();
app.MapMcp("/mcp"); // HTTP POST → http://host:port/mcp
await app.RunAsync();
```

**appsettings.json:**
```json
{
   "Transport": {
     "Type": "StreamableHttpStateful",
     "Http": {
       "Route": "/mcp",
       "IdleTimeoutSeconds": 300,
       "MaxIdleSessionCount": 1024,
       "PerSessionExecutionContext": true
     }
   }
}
```

**會話管理:**
- SDK 自動處理 `Etag` (session_id) header 的會話追蹤
- 首次請求建立新會話，後續請求攜帶 session ID 繼續
- 超過 `IdleTimeout` 的空閒會話會被自動清除

---

### C. SSE 傳輸層 (傳統模式)

**⚠️ 注意:** SSE 傳輸層已被 MCP Spec 淘汰，建議遷移至 Streamable HTTP。

**傳輸機制:** Server-Sent Events + HTTP POST  
**適用場景:** 需要持續推送更新的場景

```csharp
var builder = WebApplication.CreateBuilder(args);

// 1. 設定 SSE 傳輸層
var mcpBuilder = builder.Services.AddMcpServer()
    .WithHttpTransport(options =>
    {
        options.Stateless = false;

        #pragma warning disable MCP9004, MCP9006
        options.EnableLegacySse = true;              // ← 啟用 SSE 模式
        options.IdleTimeout = TimeSpan.FromSeconds(300);
        options.MaxIdleSessionCount = 1024;
        #pragma warning restore MCP9004, MCP9006
    });

// 2. 註冊工具
mcpBuilder.WithTools<MyToolClass>();

// 3. 建構並映射路由
var app = builder.Build();
app.MapMcp("/mcp"); // SSE 端點 → http://host:port/mcp/sse
await app.RunAsync();
```

**appsettings.json:**
```json
{
   "Transport": {
     "Type": "Sse",
     "Http": {
       "Route": "/mcp",
       "IdleTimeoutSeconds": 300,
       "MaxIdleSessionCount": 1024
     }
   }
}
```

**端點路由:**
- SSE 連接: `GET http://host:port/mcp/sse` (text/event-stream)
- 訊息接收: `POST http://host:port/mcp/messages`

---

### D. In-Memory 傳輸層 (測試用)

**⚠️ 重要:** In-memory 傳輸層不透過 IHost/WebApplication 設定。

**傳輸機制:** System.IO.Pipelines 在記憶體中傳遞數據  
**適用場景:** 單元測試、整合測試、嵌入式應用程式

#### 基本用法

```csharp
using ModelContextProtocol;

// Step 1: 建立 in-memory transport (兩端共用同一個 Pipe)
var serverTransport = new InMemoryHttpTransport.ServerEndpoint();
var clientTransport = new InMemoryHttpTransport.ClientEndpoint(serverTransport);

// Step 2: 設定 Server 選項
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

// Step 3: 設定 Client 選項
var clientOptions = new McpClientOptions
{
    Server = new() { Name = "TestServer", Version = "1.0.0" }
};

// Step 4: 建立並連接兩端
await using var server = new McpServer(serverOptions, serverTransport);
await using var client = new McpClient(clientOptions, clientTransport);

await server.ConnectAsync();
await client.ConnectAsync();

// Step 5: 使用 Client 呼叫工具
var tools = await client.ListToolsAsync();
```

#### xUnit 測試範例

```csharp
using ModelContextProtocol;
using Xunit;

public class McpServerTests
{
    [Fact]
    public async Task Test_ListTools_ReturnsAllRegisteredTools()
    {
        // Arrange
        var serverTransport = new InMemoryHttpTransport.ServerEndpoint();
        var clientTransport = new InMemoryHttpTransport.ClientEndpoint(serverTransport);

        var serverOptions = new McpServerOptions
        {
            Implementation = new() { Name = "TestServer", Version = "1.0.0" },
            Capabilities = new() { Tools = new() { ListChanged = true, Enable = true } }
        };

        await using var server = new McpServer(serverOptions, serverTransport);
        await using var client = new McpClient(
            new McpClientOptions { Server = new() { Name = "TestServer", Version = "1.0.0" } },
            clientTransport);

        await server.ConnectAsync();
        await client.ConnectAsync();

        // Act
        var tools = await client.ListToolsAsync();

        // Assert
        Assert.True(tools.Count > 0, "Server should have at least one tool");
    }
}
```

#### 嵌入式應用程式範例

```csharp
using ModelContextProtocol;

/// <summary>
/// MCP Server 嵌入服務
/// </summary>
public class EmbeddedMcpService : IAsyncDisposable
{
    private McpServer? _server;
    private readonly InMemoryHttpTransport.ServerEndpoint _serverTransport;

    public EmbeddedMcpService()
    {
        _serverTransport = new InMemoryHttpTransport.ServerEndpoint();
    }

    public async Task InitializeAsync()
    {
        var serverOptions = new McpServerOptions
        {
            Implementation = new() { Name = "EmbeddedMcpServer", Version = "1.0.0" },
            Capabilities = new() { Tools = new() { ListChanged = true, Enable = true } }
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

    public async ValueTask DisposeAsync()
    {
        if (_server is not null)
        {
            await _server.DisposeAsync();
        }
    }
}
```

**完整範例請參考:** [`Examples/InMemoryExample.cs`](Examples/InMemoryExample.cs)

---

## 傳輸層 API 對照表

| API | 傳輸層 | SDK 2.0 類別 |
|-----|--------|-------------|
| `WithStdioServerTransport()` | Stdio | `IMcpServerBuilder` extension |
| `WithHttpTransport(options => ...)` | Streamable HTTP / SSE | `IMcpServerBuilder` extension |
| `new InMemoryHttpTransport.ServerEndpoint()` | In-Memory | `IServerTransport` |
| `app.MapMcp(route)` | HTTP/SSE 路由映射 | `WebApplication` extension |

---

## HttpTransportOptions 屬性說明

| 屬性 | 類型 | 預設值 | 說明 |
|------|------|--------|------|
| `Stateless` | `bool` | `true` | 是否使用無狀態模式 (SDK 2.0 推薦) |
| `IdleTimeout` | `TimeSpan` | `300s` | 空閒會話逾時時間 (有狀態模式) ⚠️舊版 API |
| `MaxIdleSessionCount` | `int` | `1024` | 最大空閒會話數 (有狀態模式) ⚠️舊版 API |
| `PerSessionExecutionContext` | `bool` | `true` | 每會話獨立的 Execution Context (有狀態模式) ⚠️舊版 API |
| `EnableLegacySse` | `bool` | `false` | 啟用傳統 SSE 模式 ⚠️舊版 API |

---

## TransportConfig JSON Schema

```json
{
   "$schema": "http://json-schema.org/draft-07/schema#",
   "title": "TransportConfig",
   "type": "object",
   "properties": {
     "Type": {
       "type": "string",
       "enum": [
         "Stdio",
         "StreamableHttpStateless",
         "StreamableHttpStateful",
         "Sse",
         "InMemory"
       ],
       "default": "Stdio"
     },
     "Http": {
       "type": "object",
       "properties": {
         "Route": {
           "type": "string",
           "default": "/mcp"
         },
         "IdleTimeoutSeconds": {
           "type": "integer",
           "default": 300
         },
         "MaxIdleSessionCount": {
           "type": "integer",
           "default": 1024
         },
         "PerSessionExecutionContext": {
           "type": "boolean",
           "default": true
         }
       }
     }
   }
}
```

---

## 專案結構

```
MyMcpServer/
├── Program.cs                      # 主程式 - 傳輸層切換邏輯
├── appsettings.json               # 預設設定
├── Config/
│   └── TransportConfig.cs         # 傳輸層配置類別
├── Extensions/
│   └── TransportExtensions.cs     # 擴充方法 (參考用)
├── Tools/
│   ├── RandomNumberTools.cs       # 隨機數工具
│   └── StockInfoTools.cs          # 股票資訊工具
├── Examples/
│   └── InMemoryExample.cs         # In-Memory 傳輸層測試範例
└── README.md                      # 本文件
```

---

## 可用工具

### GetRandomNumber

產生指定範圍內的隨機整數。

**參數:**
- `min` (int, 可選): 最小值 (含)，預設 0
- `max` (int, 可選): 最大值 (不含)，預設 100

**呼叫範例:**
```json
{ "name": "get_random_number", "arguments": { "min": 1, "max": 100 } }
```

### GetStockInfo

查詢台灣證券交易所上市或上櫃股票即時報價資訊。

**參數:**
- `symbol` (string, 必填): 股票代號，例如: 2330 (上市), 2317 (鴻海), 00670L.tw (上櫃)

**呼叫範例:**
```json
{ "name": "get_stock_info", "arguments": { "symbol": "2330" } }
```

---

## 建構與發布

### 本地測試

```bash
# 編譯
dotnet build

# 執行 (Stdio 模式)
dotnet run

# 執行 (HTTP 模式)
dotnet run --transport=StreamableHttpStateless
```

### 發布為 NuGet 套件

```bash
# 建立套件
dotnet pack -c Release

# 上傳到 NuGet.org
dotnet nuget push bin/Release/*.nupkg \
  --api-key <your-api-key> \
  --source https://api.nuget.org/v3/index.json
```

### 發布為自包含執行檔

```bash
# macOS ARM64
dotnet publish -c Release -r osx-arm64 --self-contained

# Windows x64
dotnet publish -c Release -r win-x64 --self-contained

# Linux x64
dotnet publish -c Release -r linux-x64 --self-contained
```

---

## 更多資訊

- [MCP C# SDK v2](https://csharp.sdk.modelcontextprotocol.io/v2/)
- [ModelContextProtocol 規範](https://spec.modelcontextprotocol.io/)
- [.NET MCP Server 指南](https://aka.ms/nuget/mcp/guide)