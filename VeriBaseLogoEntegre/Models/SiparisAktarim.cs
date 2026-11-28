namespace VeriBaseLogoEntegre.Models
{
    public enum AktarimDurumu
    {
        Bekliyor = 0,
        Aktarildi = 1,
        Hata = 2
    }

    public class SiparisAktarim
    {
        public int Id { get; set; }
        public long VeribaseSiparisId { get; set; }
        public string? VeribaseSiparisNo { get; set; }
        public string? LogoFaturaNo { get; set; }
        public AktarimDurumu Durum { get; set; }
        public string? HataMesaji { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public DateTime? AktarimTarihi { get; set; }
        public DateTime? SiparisTarihi { get; set; }
    }
}