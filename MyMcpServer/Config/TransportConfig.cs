using System.Text.Json.Serialization;

namespace MyMcpServer.Config;

/// <summary>
/// 傳輸層類型枚舉
/// 對應 MCP C# SDK 2.0 支援的所有傳輸機制
/// </summary>
public enum TransportType
{
    /// <summary>
    /// 標準輸入/輸出串流傳輸 (Standard I/O)
    /// 最適合本地整合，MCP Server 作為 Client 的子程序運行
    /// </summary>
    Stdio = 0,

    /// <summary>
    /// Streamable HTTP 傳輸 (無狀態模式)
    /// 推薦用於遠端伺服器，支援雙向串流
    /// 不分配 Mcp-Session-Id，簡化部署，支援水平擴展
    /// </summary>
    StreamableHttpStateless = 1,

    /// <summary>
    /// Streamable HTTP 傳輸 (有狀態模式)
    /// 支援 Server-to-Client 請求、非預期通知、資源訂閱
    /// 需要在記憶體中追蹤 Mcp-Session-Id
    /// </summary>
    StreamableHttpStateful = 2,

    /// <summary>
    /// SSE 傳輸 (遺留模式，有狀態)
    /// 使用單向 Server-to-Client 串流 + 獨立的 Client-to-Server HTTP 端點
    /// 已標記為舊版，建議使用 Streamable HTTP
    /// </summary>
    Sse = 3,

    /// <summary>
    /// 記憶體傳輸 (In-memory)
    /// 使用 System.IO.Pipelines 在相同程序內連接 Client 和 Server
    /// 適合測試、嵌入 MCP Server 到更大的應用程式
    /// </summary>
    InMemory = 4
}

/// <summary>
/// Stdio 傳輸層配置
/// </summary>
public class StdioTransportConfig
{
    /// <summary>
    /// 關閉超時時間 (預設: 5 秒)
    /// </summary>
    [JsonPropertyName("shutdownTimeoutSeconds")]
    public int ShutdownTimeoutSeconds { get; set; } = 5;

    /// <summary>
    /// 傳輸層名稱標識符 (用於日誌記錄)
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; } = "StdioServerTransport";
}

/// <summary>
/// Streamable HTTP / SSE 傳輸層配置
/// </summary>
public class HttpTransportConfig
{
    /// <summary>
    /// MCP 端點路由路徑 (預設: "/mcp")
    /// </summary>
    [JsonPropertyName("route")]
    public string Route { get; set; } = "/mcp";

    /// <summary>
    /// 監聽 Port (預設: 5000)
    /// </summary>
    [JsonPropertyName("port")]
    public int Port { get; set; } = 5000;

    /// <summary>
    /// 允許的主機名稱 (以分號分隔，用於防範 DNS Rebinding)
    /// 開發環境預設: localhost;127.0.0.1;[::1]
    /// </summary>
    [JsonPropertyName("allowedHosts")]
    public string AllowedHosts { get; set; } = "localhost;127.0.0.1;[::1]";

    /// <summary>
    /// 是否啟用無狀態模式 (Streamable HTTP)
    /// Stateless = true: 不分配 Session-Id，支援水平擴展
    /// Stateless = false: 追蹤 Session-Id，支援 Server-to-Client 請求
    /// </summary>
    [JsonPropertyName("stateless")]
    public bool Stateless { get; set; } = true;

    /// <summary>
    /// 是否啟用遺留 SSE 端點 (已標記為舊版)
    /// SSE 總是需要有狀態模式，當 Stateless = true 時不會映射 SSE 端點
    /// </summary>
    [JsonPropertyName("enableLegacySse")]
    public bool EnableLegacySse { get; set; } = false;

     /// <summary>
     /// Session 閒置超時時間 (秒) - 對應 HttpServerTransportOptions.IdleTimeout
     /// 伺服器在沒有任何活躍請求的情況下等待多久後超時 MCP session
     /// 預設: 300 秒 (5 分鐘)
     /// </summary>
     [JsonPropertyName("idleTimeoutSeconds")]
    public int IdleTimeoutSeconds { get; set; } = 300;

     /// <summary>
     /// 最大閒置 session 數量 - 對應 HttpServerTransportOptions.MaxIdleSessionCount
     /// 用於限制記憶體中可閒置的 session 數量
     /// 預設: 1024
     /// </summary>
     [JsonPropertyName("maxIdleSessionCount")]
    public int MaxIdleSessionCount { get; set; } = 1024;

     /// <summary>
     /// EventStreamStore 類型 - 對應 HttpServerTransportOptions.EventStreamStore
     /// 用於重連恢復功能，當客戶端以 Last-Event-ID 標頭重連時可重新播放事件
     /// 需要實作 ISseEventStreamStore 介面
     /// </summary>
     [JsonPropertyName("eventStreamStoreType")]
    public string? EventStreamStoreType { get; set; } = null;

     /// <summary>
     /// 是否使用單一執行內容 - 對應 HttpServerTransportOptions.PerSessionExecutionContext
     /// true: 整個 session 使用單一執行內容 (預設)
     /// </summary>
     [JsonPropertyName("perSessionExecutionContext")]
    public bool PerSessionExecutionContext { get; set; } = true;

    /// <summary>
    /// CORS 允許的來源 (以分號分隔)
    /// 僅在需要瀏覽器跨域存取時啟用
    /// </summary>
    [JsonPropertyName("allowedOrigins")]
    public string? AllowedOrigins { get; set; } = null;

    /// <summary>
    /// 是否強制使用 HTTPS (生產環境建議啟用)
    /// </summary>
    [JsonPropertyName("requireHttps")]
    public bool RequireHttps { get; set; } = false;
}

/// <summary>
/// 傳輸層根配置
/// </summary>
public class TransportConfig
{
    /// <summary>
    /// 要使用的傳輸層類型
    /// 可透過命令行參數 --transport 覆蓋，或環境變數 MCP_TRANSPORT
    /// </summary>
    [JsonPropertyName("type")]
    public TransportType Type { get; set; } = TransportType.Stdio;

    /// <summary>
    /// Stdio 傳輸層設定
    /// </summary>
    [JsonPropertyName("stdio")]
    public StdioTransportConfig Stdio { get; set; } = new();

    /// <summary>
    /// HTTP 傳輸層設定 (Streamable HTTP / SSE)
    /// </summary>
    [JsonPropertyName("http")]
    public HttpTransportConfig Http { get; set; } = new();
}