using VeriBaseLogoEntegreService.Models;

namespace VeriBaseLogoEntegreService.Services.Interfaces
{
    public interface ILogoOrderService
    {
        Task<(bool Success, string? LogoOrderNo, string? ErrorMessage)> CreateSalesOrderAsync(VeribaseOrder order);

        /// <summary>
        /// Verilen SLIPNR listesinden Logo'da GERÇEKTEN var olanları döner.
        /// Dönen kümede olmayan SLIPNR'ler Logo'dan silinmiş demektir.
        /// </summary>
        Task<(bool Success, HashSet<string> ExistingSlipNumbers, string? ErrorMessage)> CheckSlipNumbersExistAsync(List<string> slipNumbers);
    }
}