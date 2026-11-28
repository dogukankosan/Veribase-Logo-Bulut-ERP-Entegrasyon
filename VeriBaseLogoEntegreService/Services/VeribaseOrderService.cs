using Newtonsoft.Json.Linq;
using VeriBaseLogoEntegreService.Models;
using VeriBaseLogoEntegreService.Services.Interfaces;

namespace VeriBaseLogoEntegreService.Services
{
    public class VeribaseOrderService : IVeribaseOrderService
    {
        private const int MaxWindowDays = 45;
        private const string Source = nameof(VeribaseOrderService);
        private readonly IVeribaseSettingsService _veribaseService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogService _logService;
        public VeribaseOrderService(
            IVeribaseSettingsService veribaseService,
            IHttpClientFactory httpClientFactory,
            ILogService logService)
        {
            _veribaseService = veribaseService;
            _httpClientFactory = httpClientFactory;
            _logService = logService;
        }
        public async Task<(bool Success, List<VeribaseOrder> Orders, string? ErrorMessage)> GetOrdersWindowedAsync(DateTime fromDate, DateTime toDate)
        {
            List<VeribaseOrder> allOrders = new List<VeribaseOrder>();
            DateTime windowStart = fromDate;
            while (windowStart < toDate)
            {
                DateTime windowEnd = windowStart.AddDays(MaxWindowDays);
                if (windowEnd > toDate) windowEnd = toDate;
                var result = await GetOrdersAsync(windowStart, windowEnd);
                if (!result.Success)
                    return (false, allOrders, result.ErrorMessage);
                allOrders.AddRange(result.Orders);
                windowStart = windowEnd;
            }
            return (true, allOrders, null);
        }
        public async Task<(bool Success, VeribaseOrder? Order, string? ErrorMessage)> GetSingleOrderByKnownDateAsync(long veribaseOrderId, DateTime approxDate)
        {
            // Bilinen tarihin 1 gün öncesi/sonrası - saat farkı/zaman dilimi kaymalarına
            // karşı güvenlik payı. Küçük bir aralık, gereksiz veri çekmeyi önler.
            DateTime from = approxDate.AddDays(-1);
            DateTime to = approxDate.AddDays(1);
            var result = await GetOrdersAsync(from, to);
            if (!result.Success)
                return (false, null, result.ErrorMessage);
            VeribaseOrder? match = result.Orders.FirstOrDefault(o => o.Id == veribaseOrderId);
            return (true, match, null);
        }
        private async Task<(bool Success, List<VeribaseOrder> Orders, string? ErrorMessage)> GetOrdersAsync(DateTime fromDate, DateTime toDate)
        {
            try
            {
                var settingsResult = await _veribaseService.GetSettingsAsync();
                if (!settingsResult.Success || settingsResult.Settings == null)
                    return (false, new List<VeribaseOrder>(), settingsResult.ErrorMessage);
                var tokenResult = await _veribaseService.EnsureValidTokenAsync();
                if (!tokenResult.Success || tokenResult.AccessToken == null)
                    return (false, new List<VeribaseOrder>(), tokenResult.ErrorMessage);
                VeribaseSettings? settings = settingsResult.Settings;
                string start = fromDate.ToString("yyyy-MM-dd");
                string end = toDate.ToString("yyyy-MM-dd");
                string url = $"https://{settings.CompanyDomain}/webservices/VeribaseWS/veribase_r.svc/v2/json/GetOrders/{settings.UserId}/{start}/{end}";
                HttpClient? httpClient = _httpClientFactory.CreateClient("default");
                httpClient.DefaultRequestHeaders.Clear();
                httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
                httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {tokenResult.AccessToken}");
                using HttpResponseMessage? response = await httpClient.GetAsync(url);
                string jsonResponse = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    await _logService.LogErrorAsync(Source,
                        $"GetOrders hatası ({start} - {end}): {response.StatusCode} - {jsonResponse}");
                    return (false, new List<VeribaseOrder>(), $"HTTP {response.StatusCode}: {jsonResponse}");
                }
                if (string.IsNullOrWhiteSpace(jsonResponse))
                    return (true, new List<VeribaseOrder>(), null);
                JObject json = JObject.Parse(jsonResponse);
                JArray? recordsArray = json["records"] as JArray;
                if (recordsArray == null || recordsArray.Count == 0)
                    return (true, new List<VeribaseOrder>(), null);
                List<VeribaseOrder> orders = new List<VeribaseOrder>();
                foreach (var rec in recordsArray)
                {
                    VeribaseOrder order = new VeribaseOrder
                    {
                        Id = rec["id"]?.Value<long>() ?? 0,
                        OrderDate = rec["order_date"]?.Value<DateTime>() ?? DateTime.MinValue,
                        ApprovalDate = rec["approval_date"] != null ? rec["approval_date"]!.Value<DateTime>() : null,
                        ContactId = rec["contact_id"]?.Value<long>() ?? 0,
                        Gln = rec["gln"]?.ToString() ?? string.Empty,
                        OwnerCode = rec["owner_code"]?.ToString() ?? string.Empty,
                        StoreCode = rec["store_code"]?.ToString() ?? string.Empty,
                        Description = rec["description"]?.ToString() ?? string.Empty
                    };
                    JArray? detailsArray = rec["details"] as JArray;
                    if (detailsArray != null)
                    {
                        foreach (JToken det in detailsArray)
                        {
                            order.Details.Add(new VeribaseOrderDetail
                            {
                                OrderId = det["order_id"]?.Value<long>() ?? 0,
                                ProdCode = det["prod_code"]?.ToString() ?? string.Empty,
                                Barcode = det["barcode"]?.ToString() ?? string.Empty,
                                OrderAmount = det["order_amount"] != null ? decimal.Parse(det["order_amount"]!.ToString(), System.Globalization.CultureInfo.InvariantCulture) : 0,
                                Price = det["price"] != null ? decimal.Parse(det["price"]!.ToString(), System.Globalization.CultureInfo.InvariantCulture) : 0,
                                VatRatePercent = det["prod_tax_rate"]?.Value<decimal>() ?? 0,
                                DiscountRate = det["discount_rate"] != null ? decimal.Parse(det["discount_rate"]!.ToString(), System.Globalization.CultureInfo.InvariantCulture) : 0,
                                MfAmount = det["mf_amount"] != null ? decimal.Parse(det["mf_amount"]!.ToString(), System.Globalization.CultureInfo.InvariantCulture) : 0,
                                ExtraMfAmount = det["extra_mf_amount"] != null ? decimal.Parse(det["extra_mf_amount"]!.ToString(), System.Globalization.CultureInfo.InvariantCulture) : 0
                            });
                        }
                    }
                    orders.Add(order);
                }
                return (true, orders, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, $"GetOrdersAsync exception ({fromDate:yyyy-MM-dd} - {toDate:yyyy-MM-dd})", ex);
                return (false, new List<VeribaseOrder>(), ex.Message);
            }
        }
    }
}