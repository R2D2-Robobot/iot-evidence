using System.Data;
using MySqlConnector;
using WebApiNCapas.Entities;

namespace WebApiNCapas.Data;

/// <summary>
/// Implementación de IProductoRepository con ADO.NET NATIVO (sin ORM / sin Entity Framework).
/// Ideal para fines didácticos:
/// 1. Muestra la apertura explícita de conexiones (MySqlConnection).
/// 2. Configura comandos hacia Procedimientos Almacenados (MySqlCommand con CommandType.StoredProcedure).
/// 3. Asigna parámetros con tipos seguros (MySqlParameter) para evitar SQL Injection.
/// 4. Mapea manualmente las filas de resultados (MySqlDataReader) hacia objetos C#.
/// </summary>
public class ProductoRepository : IProductoRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public ProductoRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>
    /// Ejecuta el SP 'sp_ObtenerProductos' y lee fila por fila mediante MySqlDataReader.
    /// </summary>
    public async Task<IEnumerable<Producto>> ObtenerTodosAsync()
    {
        var lista = new List<Producto>();

        // 'await using' asegura que la conexión se cierre y libere de la memoria al terminar el bloque
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();

        // Creamos el comando indicando el nombre del Procedimiento Almacenado
        await using var command = new MySqlCommand("sp_ObtenerProductos", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        // Ejecutamos la lectura
        await using var reader = await command.ExecuteReaderAsync();

        // Leemos cada registro mientras reader.ReadAsync() devuelva true
        while (await reader.ReadAsync())
        {
            lista.Add(MapearProductoDesdeReader(reader));
        }

        return lista;
    }

    /// <summary>
    /// Ejecuta el SP 'sp_ObtenerProductoPorId' enviando el parámetro @Id.
    /// </summary>
    public async Task<Producto?> ObtenerPorIdAsync(int id)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();

        await using var command = new MySqlCommand("sp_ObtenerProductoPorId", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        // Pasamos el parámetro @Id de forma tipada
        command.Parameters.Add(new MySqlParameter("@Id", MySqlDbType.Int32) { Value = id });

        await using var reader = await command.ExecuteReaderAsync();

        if (await reader.ReadAsync())
        {
            return MapearProductoDesdeReader(reader);
        }

        return null;
    }

    /// <summary>
    /// Ejecuta el SP 'sp_CrearProducto' y obtiene el nuevo Id generado usando ExecuteScalarAsync.
    /// </summary>
    public async Task<int> CrearAsync(Producto producto)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();

        await using var command = new MySqlCommand("sp_CrearProducto", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        // Mapeo explícito de parámetros (Nombre, Descripcion, Precio, Stock)
        command.Parameters.Add(new MySqlParameter("@Nombre", MySqlDbType.VarChar, 100) { Value = producto.Nombre });
        command.Parameters.Add(new MySqlParameter("@Descripcion", MySqlDbType.VarChar, 250) 
        { 
            Value = (object?)producto.Descripcion ?? DBNull.Value 
        });
        command.Parameters.Add(new MySqlParameter("@Precio", MySqlDbType.Decimal) { Precision = 10, Scale = 2, Value = producto.Precio });
        command.Parameters.Add(new MySqlParameter("@Stock", MySqlDbType.Int32) { Value = producto.Stock });

        // ExecuteScalarAsync se usa cuando el SP retorna un único valor escalar (ej: SELECT SCOPE_IDENTITY())
        var resultado = await command.ExecuteScalarAsync();
        return Convert.ToInt32(resultado);
    }

    /// <summary>
    /// Ejecuta el SP 'sp_ActualizarProducto' y verifica si se afectó al menos una fila.
    /// </summary>
    public async Task<bool> ActualizarAsync(Producto producto)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();

        await using var command = new MySqlCommand("sp_ActualizarProducto", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new MySqlParameter("@Id", MySqlDbType.Int32) { Value = producto.Id });
        command.Parameters.Add(new MySqlParameter("@Nombre", MySqlDbType.VarChar, 100) { Value = producto.Nombre });
        command.Parameters.Add(new MySqlParameter("@Descripcion", MySqlDbType.VarChar, 250) 
        { 
            Value = (object?)producto.Descripcion ?? DBNull.Value 
        });
        command.Parameters.Add(new MySqlParameter("@Precio", MySqlDbType.Decimal) { Precision = 10, Scale = 2, Value = producto.Precio });
        command.Parameters.Add(new MySqlParameter("@Stock", MySqlDbType.Int32) { Value = producto.Stock });

        var resultado = await command.ExecuteScalarAsync();
        int filasAfectadas = Convert.ToInt32(resultado);
        return filasAfectadas > 0;
    }

    /// <summary>
    /// Ejecuta el SP 'sp_EliminarProducto'.
    /// </summary>
    public async Task<bool> EliminarAsync(int id)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync();

        await using var command = new MySqlCommand("sp_EliminarProducto", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add(new MySqlParameter("@Id", MySqlDbType.Int32) { Value = id });

        var resultado = await command.ExecuteScalarAsync();
        int filasAfectadas = Convert.ToInt32(resultado);
        return filasAfectadas > 0;
    }

    /// <summary>
    /// Método auxiliar didáctico: muestra a los estudiantes cómo leer cada columna
    /// de un MySqlDataReader y verificar si contiene DBNull.
    /// </summary>
    private static Producto MapearProductoDesdeReader(MySqlDataReader reader)
    {
        return new Producto
        {
            Id = reader.GetInt32(reader.GetOrdinal("Id")),
            Nombre = reader.GetString(reader.GetOrdinal("Nombre")),
            Descripcion = reader.IsDBNull(reader.GetOrdinal("Descripcion")) 
                ? null 
                : reader.GetString(reader.GetOrdinal("Descripcion")),
            Precio = reader.GetDecimal(reader.GetOrdinal("Precio")),
            Stock = reader.GetInt32(reader.GetOrdinal("Stock")),
            FechaCreacion = reader.GetDateTime(reader.GetOrdinal("FechaCreacion"))
        };
    }
}
