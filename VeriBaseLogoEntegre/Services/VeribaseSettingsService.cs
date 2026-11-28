using Dapper;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;
using VeriBaseLogoEntegre.Data;
using VeriBaseLogoEntegre.Models;
using VeriBaseLogoEntegre.Services.Interfaces;

namespace VeriBaseLogoEntegre.Services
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
        public async Task<(bool Success, string? ErrorMessage)> SaveSettingsAsync(VeribaseSettings settings)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(settings.CompanyDomain) ||
                    string.IsNullOrWhiteSpace(settings.UserId) ||
                    string.IsNullOrWhiteSpace(settings.Password))
                {
                    return (false, "Tüm alanlar zorunludur!");
                }
                string? encDomain = _encryption.Encrypt(settings.CompanyDomain);
                string? encUserId = _encryption.Encrypt(settings.UserId);
                string? encPassword = _encryption.Encrypt(settings.Password);
                if (encDomain == null || encUserId == null || encPassword == null)
                {
                    await _logService.LogErrorAsync(Source, "Veribase ayarları şifreleme hatası");
                    return (false, "Şifreleme hatası oluştu!");
                }
                using var connection = _connectionFactory.CreateConnection();
                int existingCount = await connection.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM VeribaseSettings");
                string sql = existingCount > 0
                    ? @"UPDATE VeribaseSettings SET
                            CompanyDomain = @CompanyDomain, UserId = @UserId, Password = @Password,
                            AccessToken = NULL, TokenExpireDate = NULL"
                    : @"INSERT INTO VeribaseSettings (CompanyDomain, UserId, Password)
                        VALUES (@CompanyDomain, @UserId, @Password)";
                await connection.ExecuteAsync(sql, new
                {
                    CompanyDomain = encDomain,
                    UserId = encUserId,
                    Password = encPassword
                });
                await _logService.LogSuccessAsync(Source, "Veribase ayarları kaydedildi");
                return (true, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "SaveSettingsAsync hatası", ex);
                return (false, ex.Message);
            }
        }
        public async Task<(bool Success, VeribaseSettings? Settings, string? ErrorMessage)> GetSettingsAsync()
        {
            try
            {
                using var connection = _connectionFactory.CreateConnection();
                dynamic? row = await connection.QueryFirstOrDefaultAsync(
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
        public async Task<(bool Success, string? ErrorMessage)> DeleteSettingsAsync()
        {
            try
            {
                using var connection = _connectionFactory.CreateConnection();
                await connection.ExecuteAsync("DELETE FROM VeribaseSettings");
                await _logService.LogWarningAsync(Source, "Veribase ayarları silindi");
                return (true, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "DeleteSettingsAsync hatası", ex);
                return (false, ex.Message);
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
                JObject? json = JObject.Parse(jsonResponse);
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
        public async Task<(bool Success, string? AccessToken, string? ErrorMessage)> GetTokenAsync()
        {
            try
            {
                var settingsResult = await GetSettingsAsync();
                if (!settingsResult.Success || settingsResult.Settings == null)
                    return (false, null, settingsResult.ErrorMessage);
                VeribaseSettings? settings = settingsResult.Settings;
                var tokenResult = await RequestTokenAsync(settings);
                if (!tokenResult.Success || tokenResult.AccessToken == null)
                    return (false, null, tokenResult.ErrorMessage);
                using var connection = _connectionFactory.CreateConnection();
                await connection.ExecuteAsync(
                    "UPDATE VeribaseSettings SET AccessToken = @AccessToken, TokenExpireDate = @TokenExpireDate",
                    new { AccessToken = tokenResult.AccessToken, TokenExpireDate = DateTime.Now.AddSeconds(tokenResult.ExpiresIn) });
                await _logService.LogSuccessAsync(Source, "Veribase token alındı");
                return (true, tokenResult.AccessToken, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "GetTokenAsync hatası", ex);
                return (false, null, ex.Message);
            }
        }
        public async Task<(bool Success, string? ErrorMessage)> TestSettingsAsync(VeribaseSettings settings)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(settings.CompanyDomain) ||
                    string.IsNullOrWhiteSpace(settings.UserId) ||
                    string.IsNullOrWhiteSpace(settings.Password))
                {
                    return (false, "Tüm alanlar zorunludur!");
                }
                var tokenResult = await RequestTokenAsync(settings);
                if (!tokenResult.Success || tokenResult.AccessToken == null)
                {
                    await _logService.LogErrorAsync(Source, $"TestSettings - Token alınamadı: {tokenResult.ErrorMessage}");
                    return (false, $"Token alınamadı: {tokenResult.ErrorMessage}");
                }
                await _logService.LogSuccessAsync(Source, "Veribase ayar testi başarılı (henüz kaydedilmedi)");
                return (true, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "TestSettingsAsync exception", ex);
                return (false, $"Beklenmeyen hata: {ex.Message}");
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
                if (string.IsNullOrWhiteSpace(settings.AccessToken) || settings.TokenExpireDate == null)
                    return await GetTokenAsync();
                TimeSpan remaining = settings.TokenExpireDate.Value - DateTime.Now;
                if (remaining.TotalMinutes <= 5)
                    return await GetTokenAsync();
                return (true, settings.AccessToken, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "EnsureValidTokenAsync hatası", ex);
                return (false, null, ex.Message);
            }
        }
        public async Task<(bool Success, string? ErrorMessage)> TestConnectionAsync()
        {
            try
            {
                var tokenResult = await GetTokenAsync();
                if (!tokenResult.Success)
                {
                    await _logService.LogErrorAsync(Source, $"TestConnection - Token alınamadı: {tokenResult.ErrorMessage}");
                    return (false, $"Token alınamadı: {tokenResult.ErrorMessage}");
                }
                await _logService.LogSuccessAsync(Source, "Veribase bağlantı testi başarılı");
                return (true, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "TestConnectionAsync exception", ex);
                return (false, $"Beklenmeyen hata: {ex.Message}");
            }
        }
    }
}