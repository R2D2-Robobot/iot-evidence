// using WebApiNCapas.Business;  // descomentar al registrar servicios
using WebApiNCapas.Data;

var builder = WebApplication.CreateBuilder(args);

// ===================================================================
// Inyección de Dependencias (DI) para Arquitectura N-Capas
// ===================================================================

// 1. Fábrica de Conexiones ADO.NET (Capa Data)
builder.Services.AddSingleton<DbConnectionFactory>();

// 2. Repositorios de Acceso a Datos (Capa Data)
//    Registrar aquí los repositorios de iot_cadena_frio, por ejemplo:
//    builder.Services.AddScoped<ILecturaRepository, LecturaRepository>();

// 3. Servicios con Reglas de Negocio (Capa Business)
//    builder.Services.AddScoped<ILecturaService, LecturaService>();

// 4. Controladores y Documentación OpenAPI
builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// Configuración de la canalización de peticiones HTTP (Middleware Pipeline)
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
