namespace VeriBaseLogoEntegreService.Models
{
    public class SyncState
    {
        public int Id { get; set; }
        public DateTime? LastSyncDate { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
    public enum AktarimDurumu
    {
        Bekliyor = 0,
        Aktarildi = 1,
        Hata = 2
    }
}