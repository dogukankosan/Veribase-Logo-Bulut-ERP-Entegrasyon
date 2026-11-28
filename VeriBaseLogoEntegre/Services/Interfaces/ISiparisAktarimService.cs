using VeriBaseLogoEntegre.Models;

namespace VeriBaseLogoEntegre.Services.Interfaces
{
    public interface ISiparisAktarimService
    {
        Task<IEnumerable<SiparisAktarim>> GetAsync(
            AktarimDurumu? durum = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? search = null,
            int maxCount = 500);
        Task<(int Bekliyor, int Aktarildi, int Hata)> GetOzetAsync();

        /// <summary>Hatalı bir siparişi tekrar denenmek üzere "Bekliyor" durumuna çeker.</summary>
        Task<(bool Success, string? ErrorMessage)> ResetToPendingAsync(long veribaseSiparisId);
    }
}