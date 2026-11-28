namespace VeriBaseLogoEntegre.Services.Interfaces
{
    public interface IPasswordHasher
    {
        (string Hash, string Salt) HashPassword(string password);
        bool VerifyPassword(string password, string salt, string hash);
    }
}