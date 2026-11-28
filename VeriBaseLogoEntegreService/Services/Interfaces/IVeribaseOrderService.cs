using VeriBaseLogoEntegreService.Models;

namespace VeriBaseLogoEntegreService.Services.Interfaces
{
    public interface IVeribaseOrderService
    {
        Task<(bool Success, List<VeribaseOrder> Orders, string? ErrorMessage)> GetOrdersWindowedAsync(DateTime fromDate, DateTime toDate);

        /// <summary>
        /// 7 günlük ana pencerenin DIŞINDA kalmış, kendi tablomuzda "Bekliyor" durumunda
        /// takılı kalmış bir siparişi, bilinen (kaydedilmiş) tarihi etrafında dar bir
        /// aralıkla ÖZEL OLARAK yeniden sorgular. Bulunursa döner, bulunamazsa null.
        /// </summary>
        Task<(bool Success, VeribaseOrder? Order, string? ErrorMessage)> GetSingleOrderByKnownDateAsync(long veribaseOrderId, DateTime approxDate);
    }
}