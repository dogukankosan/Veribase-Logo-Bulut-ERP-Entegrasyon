namespace VeriBaseLogoEntegreService.Models
{
    public class VeribaseOrder
    {
        public long Id { get; set; }
        public DateTime OrderDate { get; set; }
        public DateTime? ApprovalDate { get; set; }
        public long ContactId { get; set; }
        public string Gln { get; set; } = string.Empty;
        public string OwnerCode { get; set; } = string.Empty;
        public string StoreCode { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<VeribaseOrderDetail> Details { get; set; } = new();
    }
    public class VeribaseOrderDetail
    {
        public long OrderId { get; set; }
        public string ProdCode { get; set; } = string.Empty;
        public string Barcode { get; set; } = string.Empty;
        public decimal OrderAmount { get; set; }
        public decimal Price { get; set; }
        public decimal VatRatePercent { get; set; }
        public decimal DiscountRate { get; set; }
        public decimal MfAmount { get; set; }
        public decimal ExtraMfAmount { get; set; }

        /// <summary>Toplam bedava/promosyon miktarı (mf_amount + extra_mf_amount).</summary>
        public decimal FreeQuantity => MfAmount + ExtraMfAmount;
    }
}