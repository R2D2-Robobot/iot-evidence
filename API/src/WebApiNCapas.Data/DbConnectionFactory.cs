//using Microsoft.Data.SqlClient;

//Changed the used libraries to match the new MySQL decision
using MySqlConnector;
using Microsoft.Extensions.Configuration;
namespace WebApiNCapas.Data;

/// <summary>
/// Fábrica de conexiones a MySQL usando ADO.NET puro.
/// Obtiene la cadena de conexión desde appsettings.json.
/// </summary>
public class DbConnectionFactory
{
    private readonly string _connectionString;

    public DbConnectionFactory(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("No se encontró la cadena de conexión 'DefaultConnection' en la configuración.");
    }

    /// <summary>
    /// Crea y devuelve una nueva instancia de MySqlConnection.
    /// La responsabilidad de abrirla y cerrarla con 'using' / 'await using' es del repositorio.
    /// </summary>
    public MySqlConnection CreateConnection()
    {
        return new MySqlConnection(_connectionString);
    }
}
