using Dapper;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;
using VeriBaseLogoEntegreService.Data;
using VeriBaseLogoEntegreService.Models;
using VeriBaseLogoEntegreService.Services.Interfaces;

namespace VeriBaseLogoEntegreService.Services
{
    public class VeribaseSettingsService : IVeribaseSettingsService
    {
        private readonly IDbConnectionFactory _connectionFactory;
        private readonly IEncryptionService _encryption;
        private readonly ILogService _logService;
        private readonly IHttpClientFactory _httpClientFactory;
        private const string Source = nameof(VeribaseSettingsService);
        public VeribaseSettingsService(
            IDbConnectionFactory connectionFactory,
            IEncryptionService encryption,
            ILogService logService,
            IHttpClientFactory httpClientFactory)
        {
            _connectionFactory = connectionFactory;
            _encryption = encryption;
            _logService = logService;
            _httpClientFactory = httpClientFactory;
        }
        public async Task<(bool Success, VeribaseSettings? Settings, string? ErrorMessage)> GetSettingsAsync()
        {
            try
            {
                using var connection = _connectionFactory.CreateConnection();
                var row = await connection.QueryFirstOrDefaultAsync(
                    "SELECT TOP 1 * FROM VeribaseSettings");
                if (row == null)
                    return (false, null, "Veribase ayarları bulunamadı!");
                VeribaseSettings settings = new VeribaseSettings
                {
                    Id = row.Id,
                    CompanyDomain = _encryption.Decrypt((string)row.CompanyDomain) ?? string.Empty,
                    UserId = _encryption.Decrypt((string)row.UserId) ?? string.Empty,
                    Password = _encryption.Decrypt((string)row.Password) ?? string.Empty,
                    AccessToken = row.AccessToken,
                    TokenExpireDate = row.TokenExpireDate
                };
                if (string.IsNullOrWhiteSpace(settings.CompanyDomain) ||
                    string.IsNullOrWhiteSpace(settings.UserId) ||
                    string.IsNullOrWhiteSpace(settings.Password))
                {
                    await _logService.LogErrorAsync(Source, "Veribase ayarları şifre çözme hatası");
                    return (false, null, "Ayarlar çözülürken hata oluştu!");
                }
                return (true, settings, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "GetSettingsAsync hatası", ex);
                return (false, null, ex.Message);
            }
        }
        private async Task<(bool Success, string? AccessToken, int ExpiresIn, string? ErrorMessage)> RequestTokenAsync(VeribaseSettings settings)
        {
            try
            {
                string url = $"https://{settings.CompanyDomain}/webservices/VeribaseWS/veribase_r.svc/v1/json/token";
                var requestBody = new { userid = settings.UserId, password = settings.Password };
                HttpClient? httpClient = _httpClientFactory.CreateClient("default");
                using StringContent content = new StringContent(
                    JsonConvert.SerializeObject(requestBody),
                    Encoding.UTF8, "application/json");
                using HttpResponseMessage? response = await httpClient.PostAsync(url, content);
                string jsonResponse = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    string error = $"Veribase token alma hatası: {response.StatusCode} - {jsonResponse}";
                    await _logService.LogErrorAsync(Source, error);
                    return (false, null, 0, error);
                }
                JObject json = JObject.Parse(jsonResponse);
                string? accessToken = json["access_token"]?.ToString();
                int expiresIn = json["expires_in"]?.Value<int>() ?? 7200;
                if (string.IsNullOrWhiteSpace(accessToken))
                {
                    await _logService.LogErrorAsync(Source, "Veribase token response'da access_token bulunamadı");
                    return (false, null, 0, "Token alınamadı!");
                }
                return (true, accessToken, expiresIn, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "RequestTokenAsync hatası", ex);
                return (false, null, 0, ex.Message);
            }
        }
        public async Task<(bool Success, string? AccessToken, string? ErrorMessage)> EnsureValidTokenAsync()
        {
            try
            {
                var settingsResult = await GetSettingsAsync();
                if (!settingsResult.Success || settingsResult.Settings == null)
                    return (false, null, settingsResult.ErrorMessage);
                VeribaseSettings? settings = settingsResult.Settings;
                bool needsNewToken = string.IsNullOrWhiteSpace(settings.AccessToken) ||
                                      settings.TokenExpireDate == null ||
                                      (settings.TokenExpireDate.Value - DateTime.Now).TotalMinutes <= 5;
                if (!needsNewToken)
                    return (true, settings.AccessToken, null);
                var tokenResult = await RequestTokenAsync(settings);
                if (!tokenResult.Success || tokenResult.AccessToken == null)
                    return (false, null, tokenResult.ErrorMessage);
                using var connection = _connectionFactory.CreateConnection();
                await connection.ExecuteAsync(
                    "UPDATE VeribaseSettings SET AccessToken = @AccessToken, TokenExpireDate = @TokenExpireDate",
                    new { AccessToken = tokenResult.AccessToken, TokenExpireDate = DateTime.Now.AddSeconds(tokenResult.ExpiresIn) });
                await _logService.LogSuccessAsync(Source, "Veribase token yenilendi (servis)");
                return (true, tokenResult.AccessToken, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "EnsureValidTokenAsync hatası", ex);
                return (false, null, ex.Message);
            }
        }
    }
}