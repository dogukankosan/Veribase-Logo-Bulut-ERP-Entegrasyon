
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;
using VeriBaseLogoEntegreService.Models;
using VeriBaseLogoEntegreService.Services.Interfaces;

namespace VeriBaseLogoEntegreService.Services
{
    public class LogoOrderService : ILogoOrderService
    {
        private const string Source = nameof(LogoOrderService);
        private const string FixedWarehouse = "01.01.03"; // OPTİ PHARMA - tek depo, sabit
        private readonly IBulutERPSettingsService _bulutErpService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogService _logService;
        public LogoOrderService(
            IBulutERPSettingsService bulutErpService,
            IHttpClientFactory httpClientFactory,
            ILogService logService)
        {
            _bulutErpService = bulutErpService;
            _httpClientFactory = httpClientFactory;
            _logService = logService;
        }
        public async Task<(bool Success, string? LogoOrderNo, string? ErrorMessage)> CreateSalesOrderAsync(VeribaseOrder order)
        {
            try
            {
                var settingsResult = await _bulutErpService.GetSettingsAsync();
                if (!settingsResult.Success || settingsResult.Settings == null)
                    return (false, null, settingsResult.ErrorMessage);
                var tokenResult = await _bulutErpService.EnsureValidTokenAsync();
                if (!tokenResult.Success || tokenResult.AccessToken == null)
                    return (false, null, tokenResult.ErrorMessage);
                BulutERPSettings? settings = settingsResult.Settings;
                if (order.Details.Count == 0)
                    return (false, null, "Siparişte hiç kalem yok, Logo'ya gönderilmedi.");
                List<object> items = new List<object>();
                foreach (VeribaseOrderDetail d in order.Details)
                {
                    decimal totalQuantity = d.OrderAmount + d.FreeQuantity;
                    decimal totalAmount = d.OrderAmount * d.Price;
                    decimal effectiveUnitPrice = totalQuantity > 0
                        ? Math.Round(totalAmount / totalQuantity, 5)
                        : d.Price;

                    // description alanı Logo tarafından her zaman ürünün kendi adıyla eziliyor
                    // (barkoddan otomatik çekiliyor) - ama description2 KALICI, Logo dokunmuyor.
                    // Promosyon notunu bu yüzden description2'ye yazıyoruz.
                    string? description2 = d.FreeQuantity > 0
                        ? $"MF: {d.FreeQuantity:0.##} adet promosyon dahil (toplam {totalQuantity:0.##} adet)"
                        : null;

                    items.Add(new
                    {
                        code = d.Barcode,
                        description2 = description2,
                        quantity = totalQuantity,
                        unit = 46,
                        unitCode = "ADET",
                        unitPrice = effectiveUnitPrice,
                        vatratePercent = d.VatRatePercent,
                        vatincluded = false,
                        warehouse = FixedWarehouse
                    });

                    if (d.DiscountRate > 0)
                    {
                        items.Add(new
                        {
                            type = 2,
                            percent = d.DiscountRate,
                            warehouse = FixedWarehouse
                        });
                    }
                }
                string documentNo = $"VB-{order.Id}";
                var payload = new
                {
                    no = documentNo,
                    date = order.OrderDate.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz"),
                    documentDate = order.OrderDate.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz"),
                    orgUnit = "01",
                    warehouse = FixedWarehouse,
                    department = "01",
                    arap = order.Gln,
                    code4 = order.Gln,
                    descriptionOther = string.IsNullOrWhiteSpace(order.Description) ? "Veribase" : order.Description,
                    customerOrderNumber = order.Id.ToString(),
                    orderDiscountDTO = items
                };
                string jsonContent = JsonConvert.SerializeObject(payload);
                // DEBUG - Logo'ya gerçekten ne gönderdiğimizi görmek için tam payload'ı logluyoruz.
                await _logService.LogInfoAsync(Source, $"Sipariş {order.Id} için Logo'ya gönderilen payload: {jsonContent}");

                HttpClient? httpClient = _httpClientFactory.CreateClient("default");
                httpClient.DefaultRequestHeaders.Clear();
                httpClient.DefaultRequestHeaders.Add("access-token", tokenResult.AccessToken);
                httpClient.DefaultRequestHeaders.Add("firm", settings.FirmNr.Trim());
                httpClient.DefaultRequestHeaders.Add("lang", "TRTR");
                httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
                string apiUrl = $"{settings.ServerUrl.TrimEnd('/')}/{settings.MachineID}/logo/restservices/rest/v2.0/salesOrder";
                using StringContent content = new StringContent(jsonContent, Encoding.UTF8, "application/json");
                using HttpResponseMessage? response = await httpClient.PostAsync(apiUrl, content);
                string responseContent = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    await _logService.LogErrorAsync(Source,
                        $"Logo sipariş POST hatası - Sipariş {order.Id}: {response.StatusCode} - {responseContent}");
                    return (false, null, $"HTTP {response.StatusCode}: {responseContent}");
                }
                JObject responseJson = JObject.Parse(responseContent);
                string? logoOrderNo = responseJson["no"]?.ToString() ?? documentNo;
                await _logService.LogSuccessAsync(Source, $"Veribase sipariş {order.Id} -> Logo sipariş {logoOrderNo} oluşturuldu.");
                return (true, logoOrderNo, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, $"CreateSalesOrderAsync exception - Sipariş {order.Id}", ex);
                return (false, null, ex.Message);
            }
        }
        /// <summary>
        /// Logo'daki U_$V(firm)_01_ORDERSLIPS tablosunda verilen SLIPNR'lerden hangileri
        /// GERÇEKTEN var, sorgular. Limit zorlanmasın diye çağıran taraf (OrderSyncService)
        /// bu listeyi zaten 50'şerlik gruplar halinde gönderiyor.
        /// </summary>
        public async Task<(bool Success, HashSet<string> ExistingSlipNumbers, string? ErrorMessage)> CheckSlipNumbersExistAsync(List<string> slipNumbers)
        {
            HashSet<string> existing = new HashSet<string>();
            if (slipNumbers == null || slipNumbers.Count == 0)
                return (true, existing, null);
            try
            {
                var settingsResult = await _bulutErpService.GetSettingsAsync();
                if (!settingsResult.Success || settingsResult.Settings == null)
                    return (false, existing, settingsResult.ErrorMessage);
                var tokenResult = await _bulutErpService.EnsureValidTokenAsync();
                if (!tokenResult.Success || tokenResult.AccessToken == null)
                    return (false, existing, tokenResult.ErrorMessage);
                BulutERPSettings? settings = settingsResult.Settings;
                // SLIPNR'lerdeki tek tırnakları kaçır (SQL injection'a karşı, kendi
                // ürettiğimiz "VB-{id}" formatında zaten tırnak olmaz ama savunma amaçlı)
                string inClause = string.Join(",", slipNumbers.Select(s => $"'{s.Replace("'", "''")}'"));
                string sql = $"SELECT SLIPNR FROM U_$V(firm)_01_ORDERSLIPS WHERE SLIPNR IN ({inClause})";
                var requestBody = new
                {
                    querySqlText = sql,
                    dataQueryParams = $"{{\"firm\":\"{settings.FirmNr.Trim()}\"}}",
                    jsonFormat = 1,
                    maxCount = slipNumbers.Count + 10
                };
                HttpClient httpClient = _httpClientFactory.CreateClient("default");
                httpClient.DefaultRequestHeaders.Clear();
                httpClient.DefaultRequestHeaders.Add("access-token", tokenResult.AccessToken);
                httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
                string apiUrl = $"{settings.ServerUrl.TrimEnd('/')}/{settings.MachineID}/logo/restservices/rest/dataQuery/executeSelectQuery";
                using StringContent content = new StringContent(
                    JsonConvert.SerializeObject(requestBody),
                    Encoding.UTF8, "application/json");
                using HttpResponseMessage? response = await httpClient.PostAsync(apiUrl, content);
                string jsonResponse = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    await _logService.LogErrorAsync(Source, $"CheckSlipNumbersExistAsync SQL hatası: {jsonResponse}");
                    return (false, existing, $"HTTP {response.StatusCode}: {jsonResponse}");
                }
                if (string.IsNullOrWhiteSpace(jsonResponse))
                    return (true, existing, null); // hiçbiri bulunamadı, hepsi silinmiş demek
                JToken? json = JObject.Parse(jsonResponse);
                bool successful = json["successful"]?.Value<bool>() ?? false;
                if (!successful)
                {
                    string err = json["errorMessage"]?.ToString() ?? "Bilinmeyen hata";
                    await _logService.LogErrorAsync(Source, $"CheckSlipNumbersExistAsync başarısız: {err}");
                    return (false, existing, err);
                }
                JArray? rows = json["rows"] as JArray;
                if (rows != null)
                {
                    foreach (JToken row in rows)
                    {
                        string? slipNr = row["SLIPNR"]?.ToString();
                        if (!string.IsNullOrWhiteSpace(slipNr))
                            existing.Add(slipNr);
                    }
                }
                return (true, existing, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "CheckSlipNumbersExistAsync exception", ex);
                return (false, existing, ex.Message);
            }
        }
    }
}