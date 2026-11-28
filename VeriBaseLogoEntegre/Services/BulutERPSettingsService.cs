using Dapper;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;
using VeriBaseLogoEntegre.Data;
using VeriBaseLogoEntegre.Models;
using VeriBaseLogoEntegre.Services.Interfaces;

namespace VeriBaseLogoEntegre.Services
{
    public class BulutERPSettingsService : IBulutERPSettingsService
    {
        private readonly IDbConnectionFactory _connectionFactory;
        private readonly IEncryptionService _encryption;
        private readonly ILogService _logService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly string _tokenUrl;
        private const string Source = nameof(BulutERPSettingsService);

        public BulutERPSettingsService(
            IDbConnectionFactory connectionFactory,
            IEncryptionService encryption,
            ILogService logService,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration)
        {
            _connectionFactory = connectionFactory;
            _encryption = encryption;
            _logService = logService;
            _httpClientFactory = httpClientFactory;
            _tokenUrl = configuration["LogoCloud:TokenUrl"]
                ?? "https://idm.logo.cloud/legacy/sts/api/oauth/token";
        }
        public async Task<(bool Success, string? ErrorMessage)> SaveSettingsAsync(BulutERPSettings settings)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(settings.ClientId) ||
                    string.IsNullOrWhiteSpace(settings.ClientSecret) ||
                    string.IsNullOrWhiteSpace(settings.Username) ||
                    string.IsNullOrWhiteSpace(settings.Password) ||
                    string.IsNullOrWhiteSpace(settings.FirmNr) ||
                    string.IsNullOrWhiteSpace(settings.ServerUrl) ||
                    string.IsNullOrWhiteSpace(settings.MachineID))
                {
                    return (false, "Tüm alanlar zorunludur!");
                }
                string? encClientId = _encryption.Encrypt(settings.ClientId);
                string? encClientSecret = _encryption.Encrypt(settings.ClientSecret);
                string? encUsername = _encryption.Encrypt(settings.Username);
                string? encPassword = _encryption.Encrypt(settings.Password);
                string? encFirmNr = _encryption.Encrypt(settings.FirmNr);
                string? encServerUrl = _encryption.Encrypt(settings.ServerUrl);
                string? encMachineID = _encryption.Encrypt(settings.MachineID);
                if (encClientId == null || encClientSecret == null || encUsername == null ||
                    encPassword == null || encFirmNr == null || encServerUrl == null || encMachineID == null)
                {
                    await _logService.LogErrorAsync(Source, "BulutERP ayarları şifreleme hatası");
                    return (false, "Şifreleme hatası oluştu!");
                }
                using var connection = _connectionFactory.CreateConnection();
                int existingCount = await connection.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM BulutERPSettings");
                string sql = existingCount > 0
                    ? @"UPDATE BulutERPSettings SET
                            ClientId = @ClientId, ClientSecret = @ClientSecret,
                            Username = @Username, Password = @Password,
                            FirmNr = @FirmNr, ServerUrl = @ServerUrl, MachineID = @MachineID,
                            AccessToken = NULL, RefreshToken = NULL, TokenExpireDate = NULL"
                    : @"INSERT INTO BulutERPSettings
                            (ClientId, ClientSecret, Username, Password, FirmNr, ServerUrl, MachineID)
                        VALUES (@ClientId, @ClientSecret, @Username, @Password, @FirmNr, @ServerUrl, @MachineID)";
                await connection.ExecuteAsync(sql, new
                {
                    ClientId = encClientId,
                    ClientSecret = encClientSecret,
                    Username = encUsername,
                    Password = encPassword,
                    FirmNr = encFirmNr,
                    ServerUrl = encServerUrl,
                    MachineID = encMachineID
                });
                await _logService.LogSuccessAsync(Source, "BulutERP ayarları kaydedildi");
                return (true, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "SaveSettingsAsync hatası", ex);
                return (false, ex.Message);
            }
        }
        public async Task<(bool Success, BulutERPSettings? Settings, string? ErrorMessage)> GetSettingsAsync()
        {
            try
            {
                using var connection = _connectionFactory.CreateConnection();
                dynamic? row = await connection.QueryFirstOrDefaultAsync(
                    "SELECT TOP 1 * FROM BulutERPSettings");
                if (row == null)
                    return (false, null, "Bulut ERP ayarları bulunamadı!");
                BulutERPSettings settings = new BulutERPSettings
                {
                    Id = row.Id,
                    ClientId = _encryption.Decrypt((string)row.ClientId) ?? string.Empty,
                    ClientSecret = _encryption.Decrypt((string)row.ClientSecret) ?? string.Empty,
                    Username = _encryption.Decrypt((string)row.Username) ?? string.Empty,
                    Password = _encryption.Decrypt((string)row.Password) ?? string.Empty,
                    FirmNr = _encryption.Decrypt((string)row.FirmNr) ?? string.Empty,
                    ServerUrl = _encryption.Decrypt((string)row.ServerUrl) ?? string.Empty,
                    MachineID = _encryption.Decrypt((string)row.MachineID) ?? string.Empty,
                    AccessToken = row.AccessToken,
                    RefreshToken = row.RefreshToken,
                    TokenExpireDate = row.TokenExpireDate
                };
                if (string.IsNullOrWhiteSpace(settings.ClientId) || string.IsNullOrWhiteSpace(settings.Username) ||
                    string.IsNullOrWhiteSpace(settings.Password) || string.IsNullOrWhiteSpace(settings.MachineID))
                {
                    await _logService.LogErrorAsync(Source, "BulutERP ayarları şifre çözme hatası");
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
                await connection.ExecuteAsync("DELETE FROM BulutERPSettings");
                await _logService.LogWarningAsync(Source, "BulutERP ayarları silindi");
                return (true, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "DeleteSettingsAsync hatası", ex);
                return (false, ex.Message);
            }
        }
        private async Task<(bool Success, string? AccessToken, string? RefreshToken, int ExpiresIn, string? ErrorMessage)> RequestTokenAsync(BulutERPSettings settings)
        {
            try
            {
                Dictionary<string, string> requestBody = new Dictionary<string, string>
                {
                    { "grant_type", "password" },
                    { "username", settings.Username },
                    { "password", settings.Password },
                    { "client_id", settings.ClientId },
                    { "client_secret", settings.ClientSecret },
                    { "lang", "TRTR" }
                };
                HttpClient? httpClient = _httpClientFactory.CreateClient("default");
                using FormUrlEncodedContent content = new FormUrlEncodedContent(requestBody);
                using HttpResponseMessage? response = await httpClient.PostAsync(_tokenUrl, content);
                string jsonResponse = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    string error = $"Token alma hatası: {response.StatusCode} - {jsonResponse}";
                    await _logService.LogErrorAsync(Source, error);
                    return (false, null, null, 0, error);
                }
                var json = JObject.Parse(jsonResponse);
                string? accessToken = json["access_token"]?.ToString();
                string? refreshToken = json["refresh_token"]?.ToString();
                int expiresIn = json["expires_in"]?.Value<int>() ?? 3600;
                if (string.IsNullOrWhiteSpace(accessToken))
                {
                    await _logService.LogErrorAsync(Source, "Token response'da access_token bulunamadı");
                    return (false, null, null, 0, "Token alınamadı!");
                }
                return (true, accessToken, refreshToken, expiresIn, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "RequestTokenAsync hatası", ex);
                return (false, null, null, 0, ex.Message);
            }
        }
        public async Task<(bool Success, string? AccessToken, string? ErrorMessage)> GetTokenAsync()
        {
            try
            {
                var settingsResult = await GetSettingsAsync();
                if (!settingsResult.Success || settingsResult.Settings == null)
                    return (false, null, settingsResult.ErrorMessage);
                BulutERPSettings? settings = settingsResult.Settings;
                var tokenResult = await RequestTokenAsync(settings);
                if (!tokenResult.Success || tokenResult.AccessToken == null)
                    return (false, null, tokenResult.ErrorMessage);
                using var connection = _connectionFactory.CreateConnection();
                await connection.ExecuteAsync(
                    @"UPDATE BulutERPSettings SET
                          AccessToken = @AccessToken, RefreshToken = @RefreshToken, TokenExpireDate = @TokenExpireDate",
                    new
                    {
                        AccessToken = tokenResult.AccessToken,
                        RefreshToken = tokenResult.RefreshToken ?? "",
                        TokenExpireDate = DateTime.Now.AddSeconds(tokenResult.ExpiresIn)
                    });
                await _logService.LogSuccessAsync(Source, "BulutERP token alındı");
                return (true, tokenResult.AccessToken, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "GetTokenAsync hatası", ex);
                return (false, null, ex.Message);
            }
        }
        public async Task<(bool Success, string? ErrorMessage)> TestSettingsAsync(BulutERPSettings settings)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(settings.ClientId) || string.IsNullOrWhiteSpace(settings.ClientSecret) ||
                    string.IsNullOrWhiteSpace(settings.Username) || string.IsNullOrWhiteSpace(settings.Password) ||
                    string.IsNullOrWhiteSpace(settings.FirmNr) || string.IsNullOrWhiteSpace(settings.ServerUrl) ||
                    string.IsNullOrWhiteSpace(settings.MachineID))
                {
                    return (false, "Tüm alanlar zorunludur!");
                }
                var tokenResult = await RequestTokenAsync(settings);
                if (!tokenResult.Success || tokenResult.AccessToken == null)
                {
                    await _logService.LogErrorAsync(Source, $"TestSettings - Token alınamadı: {tokenResult.ErrorMessage}");
                    return (false, $"Token alınamadı: {tokenResult.ErrorMessage}");
                }
                HttpClient? httpClient = _httpClientFactory.CreateClient("default");
                httpClient.DefaultRequestHeaders.Clear();
                httpClient.DefaultRequestHeaders.Add("access-token", tokenResult.AccessToken);
                httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
                var requestBody = new
                {
                    querySqlText = "SELECT LOGICALREF FROM U_$V(firm)_ARPS",
                    dataQueryParams = $"{{\"firm\":\"{settings.FirmNr.Trim()}\"}}",
                    jsonFormat = 1,
                    maxCount = 1
                };
                string apiUrl = $"{settings.ServerUrl.TrimEnd('/')}/{settings.MachineID}/logo/restservices/rest/dataQuery/executeSelectQuery";
                using StringContent content = new StringContent(
                    JsonConvert.SerializeObject(requestBody),
                    Encoding.UTF8, "application/json");
                using HttpResponseMessage? response = await httpClient.PostAsync(apiUrl, content);
                string jsonResponse = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    await _logService.LogErrorAsync(Source, $"TestSettings - SQL hatası: {jsonResponse}");
                    return (false, $"SQL sorgusu hatası: {response.StatusCode}");
                }
                JObject? json = JObject.Parse(jsonResponse);
                bool successful = json["successful"]?.Value<bool>() ?? false;
                JArray? rows = json["rows"] as JArray;
                if (!successful || rows == null || rows.Count == 0)
                {
                    await _logService.LogErrorAsync(Source, "TestSettings - sonuç yok");
                    return (false, "Test sorgusu sonuç döndürmedi! Firma numarası veya sunucu adresi hatalı olabilir.");
                }
                await _logService.LogSuccessAsync(Source, "BulutERP ayar testi başarılı (henüz kaydedilmedi)");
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
                BulutERPSettings? settings = settingsResult.Settings;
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
                var settingsResult = await GetSettingsAsync();
                if (!settingsResult.Success || settingsResult.Settings == null)
                    return (false, settingsResult.ErrorMessage);
                BulutERPSettings? settings = settingsResult.Settings;
                var tokenResult = await GetTokenAsync();
                if (!tokenResult.Success || tokenResult.AccessToken == null)
                {
                    await _logService.LogErrorAsync(Source, $"TestConnection - Token alınamadı: {tokenResult.ErrorMessage}");
                    return (false, $"Token alınamadı: {tokenResult.ErrorMessage}");
                }
                HttpClient? httpClient = _httpClientFactory.CreateClient("default");
                httpClient.DefaultRequestHeaders.Clear();
                httpClient.DefaultRequestHeaders.Add("access-token", tokenResult.AccessToken);
                httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
                var requestBody = new
                {
                    querySqlText = "SELECT LOGICALREF FROM U_$V(firm)_ARPS",
                    dataQueryParams = $"{{\"firm\":\"{settings.FirmNr.Trim()}\"}}",
                    jsonFormat = 1,
                    maxCount = 1
                };
                string apiUrl = $"{settings.ServerUrl.TrimEnd('/')}/{settings.MachineID}/logo/restservices/rest/dataQuery/executeSelectQuery";
                using StringContent content = new StringContent(
                    JsonConvert.SerializeObject(requestBody),
                    Encoding.UTF8, "application/json");
                using HttpResponseMessage? response = await httpClient.PostAsync(apiUrl, content);
                string jsonResponse = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    await _logService.LogErrorAsync(Source, $"TestConnection - SQL hatası: {jsonResponse}");
                    return (false, $"SQL sorgusu hatası: {response.StatusCode}");
                }
                JObject? json = JObject.Parse(jsonResponse);
                bool successful = json["successful"]?.Value<bool>() ?? false;
                JArray? rows = json["rows"] as JArray;
                if (!successful || rows == null || rows.Count == 0)
                {
                    await _logService.LogErrorAsync(Source, "TestConnection - sonuç yok");
                    return (false, "Test sorgusu sonuç döndürmedi! Firma numarası veya sunucu adresi hatalı olabilir.");
                }
                await _logService.LogSuccessAsync(Source, "BulutERP bağlantı testi başarılı");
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