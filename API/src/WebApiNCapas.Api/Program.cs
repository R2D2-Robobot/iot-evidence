using WebApiNCapas.Business.Configuration;
using WebApiNCapas.Business.Context;
using WebApiNCapas.Business.Services;
using WebApiNCapas.Data;
using WebApiNCapas.Data.Repositories;
using WebApiNCapas.Entities;

var builder = WebApplication.CreateBuilder(args);

// ===================================================================
// Inyección de Dependencias (DI) para Arquitectura N-Capas
// ===================================================================

// 1. Fábrica de Conexiones ADO.NET (Capa Data)
builder.Services.AddSingleton<DbConnectionFactory>();

// 2. Repositorios de Acceso a Datos (Capa Data)
builder.Services.AddScoped<INodoRepository, NodoRepository>();
builder.Services.AddScoped<IActuadorRepository, ActuadorRepository>();
builder.Services.AddScoped<ILecturaRepository, LecturaRepository>();
builder.Services.AddScoped<IEventoRepository, EventoRepository>();
builder.Services.AddScoped<IAccesoRepository, AccesoRepository>();

// 3. Servicios con Reglas de Negocio (Capa Business)
//    Las reglas configurables se leen de la sección "ReglasNegocio" de appsettings.json
//    (si no existe, se usan los valores por defecto de ReglasNegocioOptions).
builder.Services.Configure<ReglasNegocioOptions>(builder.Configuration.GetSection(ReglasNegocioOptions.Seccion));
builder.Services.AddScoped<IContextoNodoResolver, ContextoNodoResolver>();
builder.Services.AddScoped<ILecturaService, LecturaService>();
builder.Services.AddScoped<IEventoService, EventoService>();
builder.Services.AddScoped<INodoService, NodoService>();
builder.Services.AddScoped<IAccesoService, AccesoService>();

// 4. Controladores y Documentación OpenAPI
builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// Configuración de la canalización de peticiones HTTP (Middleware Pipeline)
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    // En producción, un error inesperado responde con el mismo formato ApiResponse
    // en lugar de exponer detalles internos.
    app.UseExceptionHandler(handler => handler.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(ApiResponse<object>.Error("Error interno del servidor."));
    }));
}

// Sin app.UseHttpsRedirection(): el NodeMCU (ESP8266) se conecta por HTTP simple.
// Con la redirección activa, sus peticiones HTTP se redirigirían a HTTPS y fallarían.

app.UseAuthorization();

app.MapControllers();

app.Run();
