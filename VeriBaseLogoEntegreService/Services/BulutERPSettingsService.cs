using Dapper;
using Newtonsoft.Json.Linq;
using VeriBaseLogoEntegreService.Data;
using VeriBaseLogoEntegreService.Models;
using VeriBaseLogoEntegreService.Services.Interfaces;

namespace VeriBaseLogoEntegreService.Services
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
        public async Task<(bool Success, BulutERPSettings? Settings, string? ErrorMessage)> GetSettingsAsync()
        {
            try
            {
                using var connection = _connectionFactory.CreateConnection();
                var row = await connection.QueryFirstOrDefaultAsync(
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
                JObject json = JObject.Parse(jsonResponse);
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
        public async Task<(bool Success, string? AccessToken, string? ErrorMessage)> EnsureValidTokenAsync()
        {
            try
            {
                var settingsResult = await GetSettingsAsync();
                if (!settingsResult.Success || settingsResult.Settings == null)
                    return (false, null, settingsResult.ErrorMessage);
                BulutERPSettings? settings = settingsResult.Settings;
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
                    @"UPDATE BulutERPSettings SET
                          AccessToken = @AccessToken, RefreshToken = @RefreshToken, TokenExpireDate = @TokenExpireDate",
                    new
                    {
                        AccessToken = tokenResult.AccessToken,
                        RefreshToken = tokenResult.RefreshToken ?? "",
                        TokenExpireDate = DateTime.Now.AddSeconds(tokenResult.ExpiresIn)
                    });
                await _logService.LogSuccessAsync(Source, "BulutERP token yenilendi (servis)");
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