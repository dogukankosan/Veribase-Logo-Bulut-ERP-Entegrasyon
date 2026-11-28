namespace VeriBaseLogoEntegre.Models
{
    /// <summary>
    /// Veribase API bağlantı ayarları. DB'de hassas alanlar şifreli tutulur,
    /// bu sınıf her zaman ÇÖZÜLMÜŞ (plain) halini temsil eder.
    /// </summary>
    public class VeribaseSettings
    {
        public int Id { get; set; }
        public string CompanyDomain { get; set; } = string.Empty; // örn: optisaglik.veribase.com
        public string UserId { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;

        // Token bilgileri şifrelenmez (2 saat gibi kısa ömürlü)
        public string? AccessToken { get; set; }
        public DateTime? TokenExpireDate { get; set; }
    }
}