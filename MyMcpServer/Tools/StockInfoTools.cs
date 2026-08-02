using System.ComponentModel;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol.Server;

namespace MyMcpServer.Tools;

/// <summary>
/// 台灣股票資訊資料模型
/// </summary>
public class StockMessage
{
    [JsonPropertyName("@")]
    public string? ChannelId2 { get; set; } // 頻道識別代號

    [JsonPropertyName("tv")]
    public string? Tv { get; set; } // 當盤成交量（單筆成交張數）

    [JsonPropertyName("ps")]
    public string? Ps { get; set; } // 盤後暫估成交量

    [JsonPropertyName("pid")]
    public string? Pid { get; set; } // 委託統計流程識別碼

    [JsonPropertyName("pz")]
    public string? Pz { get; set; } // 盤後暫估成交價

    [JsonPropertyName("bp")]
    public string? Bp { get; set; } // 揭示暫存狀態旗標

    [JsonPropertyName("fv")]
    public string? Fv { get; set; } // 擬開盤/擬收盤成交量（試撮合張數）

    [JsonPropertyName("oa")]
    public string? Oa { get; set; } // 擬開盤/擬收盤最佳賣出價

    [JsonPropertyName("ob")]
    public string? Ob { get; set; } // 擬開盤/擬收盤最佳買進價

    [JsonPropertyName("m%")]
    public string? MPercent { get; set; } // 市值佔比百分比指標

    [JsonPropertyName("^")]
    public string? DateSnapshot { get; set; } // 快照快取日期

    [JsonPropertyName("key")]
    public string? Key { get; set; } // 查詢檢索鍵

    [JsonPropertyName("a")]
    public string? BestAskPrices { get; set; } // 最佳五檔「賣出」委託價格（低到高，以 _ 分隔）

    [JsonPropertyName("b")]
    public string? BestBidPrices { get; set; } // 最佳五檔「買進」委託價格（高到低，以 _ 分隔）

    [JsonPropertyName("c")]
    public string? Code { get; set; } // 股票代號

    [JsonPropertyName("#")]
    public string? HashId { get; set; } // 交易所內部流通撮合編碼

    [JsonPropertyName("d")]
    public string? Date { get; set; } // 最近交易日期（YYYYMMDD）

    [JsonPropertyName("%")]
    public string? TimeSnapshot { get; set; } // 盤後資料快照時間

    [JsonPropertyName("ch")]
    public string? ChannelId { get; set; } // 股票代碼加上國家尾綴（如 2317.tw）

    [JsonPropertyName("tlong")]
    public string? Tlong { get; set; } // Epoch 毫秒時間戳記

    [JsonPropertyName("ot")]
    public string? Ot { get; set; } // 擬開/擬收撮合時間

    [JsonPropertyName("f")]
    public string? BestAskVolumes { get; set; } // 最佳五檔「賣出」委託量（張數，對應 a）

    [JsonPropertyName("g")]
    public string? BestBidVolumes { get; set; } // 最佳五檔「買進」委託量（張數，對應 b）

    [JsonPropertyName("ip")]
    public string? Ip { get; set; } // 處置股票或特殊盤狀態旗標（0為正常）

    [JsonPropertyName("mt")]
    public string? Mt { get; set; } // 市場交易機制標記

    [JsonPropertyName("ov")]
    public string? Ov { get; set; } // 盤前/試撮累積成交總量

    [JsonPropertyName("h")]
    public string? High { get; set; } // 今日最高價

    [JsonPropertyName("i")]
    public string? InfoIndex { get; set; } // 交易所揭示序號

    [JsonPropertyName("it")]
    public string? InfoType { get; set; } // 揭示種類代碼

    [JsonPropertyName("oz")]
    public string? Oz { get; set; } // 擬開盤/擬收盤成交價（試撮價格）

    [JsonPropertyName("l")]
    public string? Low { get; set; } // 今日最低價

    [JsonPropertyName("n")]
    public string? Name { get; set; } // 股票簡稱

    [JsonPropertyName("o")]
    public string? Open { get; set; } // 今日開盤價

    [JsonPropertyName("p")]
    public string? P { get; set; } // 暫停交易/延時撮合狀態標記

    [JsonPropertyName("ex")]
    public string? Exchange { get; set; } // 交易所類型（tse:上市、otc:上櫃）

    [JsonPropertyName("s")]
    public string? S { get; set; } // 當盤累積成交量

    [JsonPropertyName("t")]
    public string? Time { get; set; } // 最近成交時間（HH:mm:ss）

    [JsonPropertyName("u")]
    public string? LimitUp { get; set; } // 今日漲停價

    [JsonPropertyName("v")]
    public string? Volume { get; set; } // 今日累積總成交量（張數）

    [JsonPropertyName("w")]
    public string? LimitDown { get; set; } // 今日跌停價

    [JsonPropertyName("nf")]
    public string? FullName { get; set; } // 公司全名

    [JsonPropertyName("y")]
    public string? YesterdayClose { get; set; } // 昨日收盤價（平盤參考價）

    [JsonPropertyName("z")]
    public string? Close { get; set; } // 當盤成交價格（最新價）

    [JsonPropertyName("ts")]
    public string? Ts { get; set; } // 撮合序號
}

/// <summary>
/// MCP tools for retrieving stock information from TWSE and TPEx.
/// </summary>
public class StockInfoTools
{
    private readonly HttpClient _httpClient;

    public StockInfoTools(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    [McpServerTool]
    [Description("查詢台灣證券交易所上市或上櫃股票即時報價資訊 (例如: 2330, 00670L.tw, 5347.tw)") ]
    public async Task<string> GetStockInfo(
        [Description("股票代號，例如: 2330 (上市), 5347 (上櫃), 00670L.tw (ETF)")] string symbol)
    {
        if (string.IsNullOrWhiteSpace(symbol))
        {
            return "錯誤：請提供有效的股票代號";
        }

        try
        {
            // 解析輸入的股票代號
            var (marketHint, code, hasMarketPrefix) = ParseStockId(symbol);
            
            // 如果使用者沒有指定市場，先查上市再查上櫃
            if (!hasMarketPrefix)
            {
                // 先嘗試查詢上市市場 (TWSE)
                var twseResult = await QueryStockInfo($"tse_{code}.tw");
                if (!string.IsNullOrEmpty(twseResult) && !IsInvalidData(twseResult))
                {
                    return twseResult;
                }

                // 再嘗試查詢上櫃市場 (TPEx/OTC)
                var otcResult = await QueryStockInfo($"otc_{code}.tw");
                if (!string.IsNullOrEmpty(otcResult) && !IsInvalidData(otcResult))
                {
                    return otcResult;
                }

                return "查無資訊：股票代號 " + code + " 在上市及上櫃市場均未找到有效資料";
            }
            else
            {
                // 使用者已指定市場，只查詢該市場
                var exCh = $"{marketHint}_{code}.tw";
                var result = await QueryStockInfo(exCh);
                
                if (string.IsNullOrEmpty(result) || IsInvalidData(result))
                {
                    return "查無資訊：股票代號 " + symbol + " 在 " + marketHint + " 市場未找到有效資料";
                }
                
                return result;
            }
        }
        catch (Exception ex)
        {
            return $"查詢股票資訊時發生錯誤: {ex.Message}";
        }
    }

    /// <summary>
    /// 解析股票代號，支援多種格式：
    /// - 純數字：2330, 2317
    /// - 帶市場前綴：tse_2330, otc_2317
    /// - 帶國家後綴：2330.tw, 00670L.tw
    /// - 完整格式：tse_2330.tw, otc_2317.tw
    /// </summary>
    private (string market, string code, bool hasMarketPrefix) ParseStockId(string stockId)
    {
        // 移除可能的國家別後綴
        var cleanId = stockId.Replace(".tw", "").Trim();
        
        // 檢查是否包含市場前綴 (tse_ 或 otc_)
        if (cleanId.StartsWith("tse_", StringComparison.OrdinalIgnoreCase))
        {
            var code = cleanId.Substring(4);
            return ("tse", code, true);
        }
        
        if (cleanId.StartsWith("otc_", StringComparison.OrdinalIgnoreCase))
        {
            var code = cleanId.Substring(4);
            return ("otc", code, true);
        }
        
        // 預設為上市市場
        return ("tse", cleanId, false);
    }

    /// <summary>
    /// 查詢股票資訊（支援 TWSE 和 TPEx API）
    /// </summary>
    private async Task<string> QueryStockInfo(string exCh)
    {
        try
        {
            // 建立 API 請求 URL
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var url = $"https://mis.twse.com.tw/stock/api/getStockInfo.jsp?ex_ch={Uri.EscapeDataString(exCh)}&json=1&delay=0&_{timestamp}";
            
            // 發送 HTTP GET 請求
            var response = await _httpClient.GetAsync(url);
            
            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[QueryStockInfo] HTTP 錯誤: {response.StatusCode} for {exCh}");
                return string.Empty;
            }
            
            var jsonContent = await response.Content.ReadAsStringAsync();
            
            // 檢查 API 回傳狀態碼
            using var doc = JsonDocument.Parse(jsonContent);
            var rtcode = doc.RootElement.TryGetProperty("rtcode", out var rtcodeEl) ? rtcodeEl.GetString() : null;
            
            // rtcode 為 "0000" 表示成功
            if (rtcode != "0000")
            {
                var msg = doc.RootElement.TryGetProperty("rtmessage", out var msgEl) ? msgEl.GetString() : "未知錯誤";
                Console.WriteLine($"[QueryStockInfo] API 錯誤 ({rtcode}): {msg} for {exCh}");
                return string.Empty;
            }
            
            // 檢查 msgArray 是否有資料
            if (!doc.RootElement.TryGetProperty("msgArray", out var msgArray) ||
                msgArray.ValueKind != JsonValueKind.Array ||
                msgArray.GetArrayLength() == 0)
            {
                // 無資料，返回空字串表示查無此股票
                return string.Empty;
            }
            
            var stockData = msgArray[0];
            
            // 使用 StockMessage 類別反序列化資料
            var stock = DeserializeStockData(stockData);
            
            // 驗證公司名稱是否有效
            var companyName = stock.FullName ?? stock.Name ?? "";
            if (string.IsNullOrWhiteSpace(companyName) || companyName == "-" || companyName == " ")
            {
                return string.Empty;
            }
            
            // 計算漲跌
            string change = "N/A";
            if (decimal.TryParse(stock.Close, out var currentPrice) && 
                decimal.TryParse(stock.YesterdayClose, out var prevPrice) && 
                prevPrice > 0)
            {
                var diff = currentPrice - prevPrice;
                var percent = (diff / prevPrice * 100);
                var sign = diff >= 0 ? "+" : "";
                change = $"{sign}{diff:F2} ({sign}{percent:F2}%)";
            }

            // 判斷市場別
            string marketName = "未知市場";
            if (exCh.StartsWith("tse_", StringComparison.OrdinalIgnoreCase))
                marketName = "上市";
            else if (exCh.StartsWith("otc_", StringComparison.OrdinalIgnoreCase))
                marketName = "上櫃";

            // 格式化回傳結果
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"【{marketName}】{companyName} ({stock.ChannelId ?? stock.Code ?? ""})");
            sb.AppendLine($"成交價: {stock.Close ?? "N/A"} 元 | 漲跌: {change}");
            sb.AppendLine($"開盤: {stock.Open ?? "N/A"} 元 | 最高: {stock.High ?? "N/A"} 元 | 最低: {stock.Low ?? "N/A"} 元 | 前收: {stock.YesterdayClose ?? "N/A"} 元");
            sb.AppendLine($"成交量: {stock.Volume ?? "N/A"} 張 | 成交金額: {FormatAmount(stock.Ov)} 元");
            
            // 顯示時間資訊
            var displayTime = "";
            if (!string.IsNullOrEmpty(stock.Date))
                displayTime += stock.Date;
            if (!string.IsNullOrEmpty(stock.Time))
            {
                if (displayTime.Length > 0) displayTime += " ";
                displayTime += stock.Time;
            }
            if (displayTime.Length > 0)
                sb.AppendLine($"即時時間: {displayTime}");
            
            // 漲停漲跌停價
            if (!string.IsNullOrEmpty(stock.LimitUp) && stock.LimitUp != "0")
                sb.AppendLine($"漲停價: {stock.LimitUp} 元 | 跌停價: {stock.LimitDown ?? "N/A"} 元");
            
            // 追加最佳五檔資訊（價格）
            sb.Append("買進五檔: ");
            var buyPrices = ParseFiveLevel(stock.BestBidPrices, stock.BestBidVolumes);
            if (!string.IsNullOrEmpty(buyPrices[0]) && buyPrices[0] != "_")
            {
                sb.AppendLine(string.Join("_", buyPrices.Take(5)));
            }
            else
            {
                sb.AppendLine("-");
            }
            
            sb.Append("賣出五檔: ");
            var sellPrices = ParseFiveLevel(stock.BestAskPrices, stock.BestAskVolumes);
            if (!string.IsNullOrEmpty(sellPrices[0]) && sellPrices[0] != "_")
            {
                sb.AppendLine(string.Join("_", sellPrices.Take(5)));
            }
            else
            {
                sb.AppendLine("-");
            }

            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[QueryStockInfo] 異常 for {exCh}: {ex.Message}");
            return string.Empty;
        }
    }

    /// <summary>
    /// 將 JSON Element 反序列化為 StockMessage
    /// </summary>
    private static StockMessage DeserializeStockData(JsonElement stockData)
    {
        var json = stockData.GetRawText();
        return JsonSerializer.Deserialize<StockMessage>(json) ?? new StockMessage();
    }

    /// <summary>
    /// 解析最佳五檔（價格_成交量）
    /// </summary>
    private static string[] ParseFiveLevel(string? prices, string? volumes)
    {
        var result = new string[5];
        if (string.IsNullOrEmpty(prices) || prices == "_")
            return result;

        var priceArr = prices.Split('_');
        var volArr = !string.IsNullOrEmpty(volumes) && volumes != "_" ? volumes.Split('_') : Array.Empty<string>();

        for (var i = 0; i < 5; i++)
        {
            var p = i < priceArr.Length ? priceArr[i] : "-";
            var v = i < volArr.Length ? volArr[i] : "0";
            result[i] = $"{p}_{v}";
        }
        return result;
    }

    /// <summary>
    /// 格式化成交金額（單位轉換）
    /// </summary>
    private static string FormatAmount(string? ov)
    {
        if (string.IsNullOrEmpty(ov) || !decimal.TryParse(ov, out var amount))
            return "N/A";

        if (amount >= 100000000)
            return $"{amount / 100000000:F2}億";
        else if (amount >= 10000)
            return $"{amount / 10000:F2}萬";
        else
            return $"{amount:F0}";
    }

    /// <summary>
    /// 安全取得 JSON 元素字串值
    /// </summary>
    private static string? GetDataElement(JsonElement parent, string propertyName)
    {
        if (parent.TryGetProperty(propertyName, out var element))
        {
            if (element.ValueKind == JsonValueKind.String)
            {
                return element.GetString();
            }
            else if (element.ValueKind == JsonValueKind.Number || element.ValueKind == JsonValueKind.Undefined)
            {
                return element.GetRawText();
            }
        }
        return null;
    }

    /// <summary>
    /// 檢查資料是否為无效（空白、亂碼、或無效公司名稱）
    /// </summary>
    private bool IsInvalidData(string result)
    {
        if (string.IsNullOrEmpty(result))
            return true;

        // 如果結果以「查無資訊」或「錯誤」開頭，視無效
        if (result.StartsWith("查無") || result.StartsWith("錯誤"))
            return true;

        return false;
    }
}