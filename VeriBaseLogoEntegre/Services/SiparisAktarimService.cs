using Dapper;
using VeriBaseLogoEntegre.Data;
using VeriBaseLogoEntegre.Models;
using VeriBaseLogoEntegre.Services.Interfaces;

namespace VeriBaseLogoEntegre.Services
{
    public class SiparisAktarimService : ISiparisAktarimService
    {
        private readonly IDbConnectionFactory _connectionFactory;
        private readonly ILogService _logService;
        private const string Source = nameof(SiparisAktarimService);
        public SiparisAktarimService(IDbConnectionFactory connectionFactory, ILogService logService)
        {
            _connectionFactory = connectionFactory;
            _logService = logService;
        }
        public async Task<IEnumerable<SiparisAktarim>> GetAsync(
            AktarimDurumu? durum = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? search = null,
            int maxCount = 500)
        {
            try
            {
                List<string> conditions = new List<string>();
                DynamicParameters parameters = new DynamicParameters();
                if (durum.HasValue)
                {
                    conditions.Add("Durum = @Durum");
                    parameters.Add("Durum", (int)durum.Value);
                }
                if (fromDate.HasValue)
                {
                    conditions.Add("OlusturmaTarihi >= @FromDate");
                    parameters.Add("FromDate", fromDate.Value.Date);
                }
                if (toDate.HasValue)
                {
                    conditions.Add("OlusturmaTarihi < @ToDate");
                    parameters.Add("ToDate", toDate.Value.Date.AddDays(1));
                }
                if (!string.IsNullOrWhiteSpace(search))
                {
                    conditions.Add("(VeribaseSiparisNo LIKE @Search OR LogoFaturaNo LIKE @Search OR HataMesaji LIKE @Search)");
                    parameters.Add("Search", $"%{search.Trim()}%");
                }
                string whereClause = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : "";
                string sql = $@"
                    SELECT TOP (@MaxCount) *
                    FROM SiparisAktarimlari
                    {whereClause}
                    ORDER BY Id DESC";
                parameters.Add("MaxCount", maxCount);
                using var connection = _connectionFactory.CreateConnection();
                return await connection.QueryAsync<SiparisAktarim>(sql, parameters);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "GetAsync hatası", ex);
                return Enumerable.Empty<SiparisAktarim>();
            }
        }
        public async Task<(int Bekliyor, int Aktarildi, int Hata)> GetOzetAsync()
        {
            try
            {
                using var connection = _connectionFactory.CreateConnection();
                var rows = await connection.QueryAsync<(int Durum, int Adet)>(
                    "SELECT Durum, COUNT(*) AS Adet FROM SiparisAktarimlari GROUP BY Durum");
                int bekliyor = 0, aktarildi = 0, hata = 0;
                foreach (var r in rows)
                {
                    if (r.Durum == 0) bekliyor = r.Adet;
                    else if (r.Durum == 1) aktarildi = r.Adet;
                    else if (r.Durum == 2) hata = r.Adet;
                }
                return (bekliyor, aktarildi, hata);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "GetOzetAsync hatası", ex);
                return (0, 0, 0);
            }
        }
        public async Task<(bool Success, string? ErrorMessage)> ResetToPendingAsync(long veribaseSiparisId)
        {
            try
            {
                using var connection = _connectionFactory.CreateConnection();
                int affected = await connection.ExecuteAsync(
                    @"UPDATE SiparisAktarimlari SET
                          Durum = 0, LogoFaturaNo = NULL, HataMesaji = NULL
                      WHERE VeribaseSiparisId = @Id",
                    new { Id = veribaseSiparisId });
                if (affected == 0)
                    return (false, "Kayıt bulunamadı.");
                await _logService.LogWarningAsync(Source, $"Sipariş {veribaseSiparisId} elle tekrar kuyruğa alındı.");
                return (true, null);
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "ResetToPendingAsync hatası", ex);
                return (false, ex.Message);
            }
        }
    }
}