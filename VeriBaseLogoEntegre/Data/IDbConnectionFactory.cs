using System.Data;

namespace VeriBaseLogoEntegre.Data
{
    public interface IDbConnectionFactory
    {
        IDbConnection CreateConnection();
    }
}