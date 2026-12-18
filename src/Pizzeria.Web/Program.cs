using Pizzeria.Core.Autenticacion;
using Pizzeria.Core.Infraestructura;
using Pizzeria.Core.Pedidos;

var builder = WebApplication.CreateBuilder(args);

// Los enums (Tamano, TipoEntrega, EstadoPedido) viajan como texto en el JSON: "Mediana", "Delivery"...
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

// Inyección de dependencias: aquí se decide qué implementación real usa cada interfaz.
builder.Services.AddSingleton<IRepositorioUsuarios, RepositorioUsuariosEnMemoria>();
builder.Services.AddSingleton<IRepositorioPedidos, RepositorioPedidosEnMemoria>();
builder.Services.AddSingleton<IHasherContrasenas, HasherSha256>();
builder.Services.AddSingleton<INotificador, NotificadorConsola>();

// Modo demo: permite mostrar el sistema en clase aunque sea fuera del horario de atención.
if (builder.Configuration.GetValue<bool>("Pizzeria:ModoDemo"))
{
    builder.Services.AddSingleton<IReloj, RelojDemo>();
}
else
{
    builder.Services.AddSingleton<IReloj, RelojSistema>();
}

builder.Services.AddSingleton<ServicioAutenticacion>();
builder.Services.AddSingleton<ServicioPedidos>();

var app = builder.Build();

// Usuarios de prueba para la demostración.
var auth = app.Services.GetRequiredService<ServicioAutenticacion>();
var repoUsuarios = app.Services.GetRequiredService<IRepositorioUsuarios>();
var hasher = app.Services.GetRequiredService<IHasherContrasenas>();
repoUsuarios.Agregar(new Usuario { NombreUsuario = "admin", HashContrasena = hasher.Hashear("Admin123"), Rol = Rol.Administrador });
auth.Registrar("cliente", "Farina2026");

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapPost("/api/login", (CredencialesDto dto, ServicioAutenticacion servicio) =>
{
    var r = servicio.IniciarSesion(dto.Usuario, dto.Contrasena);
    return r.Exito
        ? Results.Ok(new { r.Mensaje, r.Usuario!.Id, r.Usuario.NombreUsuario, Rol = r.Usuario.Rol.ToString() })
        : Results.BadRequest(new { r.Mensaje });
});

app.MapPost("/api/registro", (CredencialesDto dto, ServicioAutenticacion servicio) =>
{
    var r = servicio.Registrar(dto.Usuario, dto.Contrasena);
    return r.Exito ? Results.Ok(new { r.Mensaje }) : Results.BadRequest(new { r.Mensaje });
});

app.MapGet("/api/menu", () => Menu.Pizzas);

app.MapPost("/api/pedidos", (NuevoPedidoDto dto, ServicioPedidos servicio) =>
{
    var r = servicio.CrearPedido(dto.ClienteId, dto.Lineas, dto.TipoEntrega, dto.Direccion);
    return r.Exito ? Results.Ok(new { r.Mensaje, r.Pedido }) : Results.BadRequest(new { r.Mensaje });
});

app.MapPost("/api/pedidos/{id:int}/cancelar", (int id, int clienteId, ServicioPedidos servicio) =>
{
    var r = servicio.CancelarPedido(id, clienteId);
    return r.Exito ? Results.Ok(new { r.Mensaje }) : Results.BadRequest(new { r.Mensaje });
});

app.MapGet("/api/pedidos/cliente/{clienteId:int}", (int clienteId, ServicioPedidos servicio) =>
    servicio.HistorialCliente(clienteId));

app.MapGet("/api/reportes/dia", (ServicioPedidos servicio, IReloj reloj) =>
    servicio.ReporteDelDia(DateOnly.FromDateTime(reloj.Ahora)));

app.Run();

record CredencialesDto(string? Usuario, string? Contrasena);

record NuevoPedidoDto(int ClienteId, List<LineaPedido> Lineas, TipoEntrega TipoEntrega, string? Direccion);

/// <summary>Reloj de demostración: usa la fecha de hoy pero siempre a las 19:00.</summary>
class RelojDemo : IReloj
{
    public DateTime Ahora => DateTime.Today.AddHours(19).AddMinutes(DateTime.Now.Minute);
}
