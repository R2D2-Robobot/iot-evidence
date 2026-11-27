namespace WebApiNCapas.Data.Errors;

/// <summary>
/// Clasificación de los errores de base de datos, independiente de MySQL.
/// La capa Business decide qué responder según este tipo.
/// </summary>
public enum TipoErrorDatos
{
    /// <summary>Se violó una regla CHECK (por ejemplo, un estado no permitido). MySQL 3819.</summary>
    ViolacionRegla,

    /// <summary>Una llave foránea apunta a un registro que no existe. MySQL 1452.</summary>
    ReferenciaInvalida,

    /// <summary>Valor repetido en una columna UNIQUE. MySQL 1062.</summary>
    Duplicado,

    /// <summary>Se envió NULL a una columna obligatoria. MySQL 1048.</summary>
    ValorRequerido,

    /// <summary>No se pudo conectar o la conexión se perdió (servidor caído, red, credenciales).</summary>
    BaseDatosNoDisponible,

    /// <summary>Cualquier otro error de base de datos.</summary>
    Desconocido
}
