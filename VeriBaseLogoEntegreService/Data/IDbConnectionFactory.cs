using System.Data;

namespace VeriBaseLogoEntegreService.Data
{
    public interface IDbConnectionFactory
    {
        IDbConnection CreateConnection();
    }
}