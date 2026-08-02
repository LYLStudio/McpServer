using System.ComponentModel.DataAnnotations;

namespace MyMcpServer.Configuration;

/// <summary>
/// MCP 傳輸層類型枚舉
/// 依據 MCP C# SDK 2.0 規範，支援以下傳輸層:
/// - Stdio: 標準輸入/輸出流，用於本地進程通訊
/// - StreamableHttp: HTTP 雙向流傳輸，推薦的遠端傳輸方式
/// - SSE: Server-Sent Events，legacy 兼容模式
/// - InMemory: 記憶體內管道傳輸，用於測試或同進程场景
/// </summary>
public enum TransportType
{
    Stdio = 0,
    StreamableHttp = 1,
    SSE = 2,
    InMemory = 3
}

/// <summary>
/// MCP 傳輸層配置選項
/// </summary>
public class McpTransportOptions
{
    /// <summary>
    /// 傳輸層類型
    /// 預設為 Stdio
    /// </summary>
    public TransportType Type { get; set; } = TransportType.Stdio;

    /// <summary>
    /// HTTP 傳輸層配置 (適用於 StreamableHttp 和 SSE)
    /// </summary>
    public HttpTransportOptions Http { get; set; } = new();

    /// <summary>
    /// In-memory 傳輸層配置
    /// </summary>
    public InMemoryTransportOptions InMemory { get; set; } = new();
}

/// <summary>
/// HTTP 傳輸層配置選項
/// 用於 Streamable HTTP 和 SSE 傳輸層
/// </summary>
public class HttpTransportOptions
{
    /// <summary>
    /// HTTP 伺服器監聽的 URL
    /// 預設: http://localhost:5000
    /// </summary>
    public string? Url { get; set; } = "http://localhost:5000";

    /// <summary>
    /// MCP API 路由路徑
    /// Streamable HTTP 預設: /mcp
    /// SSE 預設: /sse
    /// </summary>
    public string? Path { get; set; } = "/mcp";

    /// <summary>
    /// SSE 傳輸層的 event 路由路徑 (僅 SSE 使用)
    /// 預設: /events
    /// </summary>
    public string? SsePath { get; set; } = "/events";

    /// <summary>
    /// HTTP 伺服器端口
    /// 若設定，將覆蓋 Url 中的端口
    /// </summary>
    public int? Port { get; set; }

    /// <summary>
    /// 是否啟用 HTTPS
    /// 預設: false
    /// </summary>
    public bool HttpsEnabled { get; set; } = false;

    /// <summary>
    /// HTTPS 憑證設定 (僅在 HttpsEnabled 為 true 時有效)
    /// </summary>
    public string? CertificatePath { get; set; }

    /// <summary>
    /// HTTPS 憑證密碼
    /// </summary>
    public string? CertificatePassword { get; set; }

    /// <summary>
    /// 請求超時時間 (秒)
    /// 預設: 30 秒
    /// </summary>
    public int RequestTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// 是否啟用 CORS
    /// 預設: false
    /// </summary>
    public bool CorsEnabled { get; set; } = false;

    /// <summary>
    /// 允許的 CORS 來源 (以逗號分隔)
    /// 預設: * (所有來源)
    /// </summary>
    public string? CorsAllowedOrigins { get; set; } = "*";

    /// <summary>
    /// 取得有效的 HTTP URL
    /// </summary>
    public string GetEffectiveUrl()
    {
        if (string.IsNullOrEmpty(Url))
        {
            return "http://localhost:5000";
        }

        var uri = new Uri(Url);
        var scheme = HttpsEnabled ? "https" : uri.Scheme;
        var port = Port.HasValue ? Port.Value : uri.Port;
        var effectivePort = scheme == "https" && port == 443 ? -1 : (scheme == "http" && port == 80 ? -1 : port);

        return new UriBuilder(scheme, uri.Host, effectivePort > 0 ? effectivePort : -1, uri.PathAndQuery).ToString();
    }
}

/// <summary>
/// In-memory 傳輸層配置選項
/// </summary>
public class InMemoryTransportOptions
{
    /// <summary>
    /// 管道名稱 (用於命名管道)
    /// 預設: mcp_server_pipe
    /// </summary>
    public string? PipeName { get; set; } = "mcp_server_pipe";

    /// <summary>
    /// 是否使用非同步 I/O
    /// 預設: true
    /// </summary>
    public bool UseAsyncIo { get; set; } = true;

    /// <summary>
    /// 讀取緩衝區大小 (bytes)
    /// 預設: 8192
    /// </summary>
    public int ReadBufferSize { get; set; } = 8192;

    /// <summary>
    /// 寫入緩衝區大小 (bytes)
    /// 預設: 8192
    /// </summary>
    public int WriteBufferSize { get; set; } = 8192;
}