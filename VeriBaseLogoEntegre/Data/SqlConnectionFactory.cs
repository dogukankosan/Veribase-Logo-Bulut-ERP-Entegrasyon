using System.Data;
using Microsoft.Data.SqlClient;

namespace VeriBaseLogoEntegre.Data
{
    /// <summary>
    /// Her çağrıda YENİ bir SqlConnection döner (ADO.NET connection pooling zaten
    /// arka planda gerçek TCP bağlantılarını havuzluyor, biz burada tekrar
    /// singleton connection tutmuyoruz - bu Dapper ile doğru kullanım şeklidir).
    /// </summary>
    public class SqlConnectionFactory : IDbConnectionFactory
    {
        private readonly string _connectionString;
        public SqlConnectionFactory(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection bağlantı dizesi appsettings.json içinde bulunamadı!");
        }
        public IDbConnection CreateConnection()
        {
            return new SqlConnection(_connectionString);
        }
    }
}