namespace VeriBaseLogoEntegre.Models
{
    /// <summary>
    /// Logo Bulut ERP bağlantı ayarları. DB'de tüm hassas alanlar şifreli tutulur,
    /// bu sınıf her zaman ÇÖZÜLMÜŞ (plain) halini temsil eder.
    /// </summary>
    public class BulutERPSettings
    {
        public int Id { get; set; }
        public string ClientId { get; set; } = string.Empty;
        public string ClientSecret { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string FirmNr { get; set; } = string.Empty;
        public string ServerUrl { get; set; } = string.Empty;
        public string MachineID { get; set; } = string.Empty;

        // Token bilgileri şifrelenmez (kısa ömürlü, hassasiyeti düşük)
        public string? AccessToken { get; set; }
        public string? RefreshToken { get; set; }
        public DateTime? TokenExpireDate { get; set; }
    }
}