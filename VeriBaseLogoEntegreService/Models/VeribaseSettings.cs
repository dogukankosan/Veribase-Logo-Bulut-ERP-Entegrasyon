namespace VeriBaseLogoEntegreService.Models
{
    public class VeribaseSettings
    {
        public int Id { get; set; }
        public string CompanyDomain { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string? AccessToken { get; set; }
        public DateTime? TokenExpireDate { get; set; }
    }
}