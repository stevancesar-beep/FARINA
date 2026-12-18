using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Pizzeria.Core.Autenticacion;
using Pizzeria.Core.Infraestructura;
using Pizzeria.Core.Pedidos;

var builder = WebApplication.CreateBuilder(args);

// No revelar el nombre del servidor (cabecera "Server: Kestrel").
builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

// Los enums (Tamano, TipoEntrega, EstadoPedido) viajan como texto en el JSON: "Mediana", "Delivery"...
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

// Sesión con cookie: el servidor sabe quién es el cliente; ya no se confía en un clienteId enviado por el navegador.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "farina.sesion";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        o.ExpireTimeSpan = TimeSpan.FromHours(2);
        o.SlidingExpiration = true;
        // Una API responde 401/403 en vez de redirigir a una página de login.
        o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Admin", p => p.RequireRole(nameof(Rol.Administrador)));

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

// Cabeceras de seguridad (corrigen las alertas de OWASP ZAP).
app.Use(async (contexto, siguiente) =>
{
    var h = contexto.Response.Headers;
    h["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self'; style-src 'self'; " +
        "img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; form-action 'self'; base-uri 'self'";
    h["X-Frame-Options"] = "DENY";
    h["X-Content-Type-Options"] = "nosniff";
    h["Referrer-Policy"] = "no-referrer";
    h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    h["Cross-Origin-Opener-Policy"] = "same-origin";
    h["Cross-Origin-Resource-Policy"] = "same-origin";
    if (contexto.Request.Path.StartsWithSegments("/api"))
    {
        h["Cache-Control"] = "no-store";
    }
    await siguiente();
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

app.MapPost("/api/login", async (CredencialesDto dto, ServicioAutenticacion servicio, HttpContext http) =>
{
    var r = servicio.IniciarSesion(dto.Usuario, dto.Contrasena);
    if (!r.Exito)
    {
        return Results.BadRequest(new { r.Mensaje });
    }

    var u = r.Usuario!;
    var identidad = new ClaimsIdentity(
        new[]
        {
            new Claim(ClaimTypes.NameIdentifier, u.Id.ToString()),
            new Claim(ClaimTypes.Name, u.NombreUsuario),
            new Claim(ClaimTypes.Role, u.Rol.ToString())
        },
        CookieAuthenticationDefaults.AuthenticationScheme);
    await http.SignInAsync(new ClaimsPrincipal(identidad));
    return Results.Ok(new { r.Mensaje, u.NombreUsuario, Rol = u.Rol.ToString() });
});

app.MapPost("/api/logout", async (HttpContext http) =>
{
    await http.SignOutAsync();
    return Results.Ok();
});

app.MapGet("/api/sesion", (ClaimsPrincipal u) =>
    Results.Ok(new { NombreUsuario = u.Identity!.Name, Rol = u.FindFirstValue(ClaimTypes.Role) }))
    .RequireAuthorization();

app.MapPost("/api/registro", (CredencialesDto dto, ServicioAutenticacion servicio) =>
{
    var r = servicio.Registrar(dto.Usuario, dto.Contrasena);
    return r.Exito ? Results.Ok(new { r.Mensaje }) : Results.BadRequest(new { r.Mensaje });
});

app.MapGet("/api/menu", () => Menu.Pizzas);

var pedidos = app.MapGroup("/api/pedidos").RequireAuthorization();

pedidos.MapPost("/", (NuevoPedidoDto dto, ServicioPedidos servicio, ClaimsPrincipal u) =>
{
    var r = servicio.CrearPedido(ClienteId(u), dto.Lineas, dto.TipoEntrega, dto.Direccion);
    return r.Exito ? Results.Ok(new { r.Mensaje, r.Pedido }) : Results.BadRequest(new { r.Mensaje });
});

pedidos.MapPost("/{id:int}/cancelar", (int id, ServicioPedidos servicio, ClaimsPrincipal u) =>
{
    var r = servicio.CancelarPedido(id, ClienteId(u));
    return r.Exito ? Results.Ok(new { r.Mensaje }) : Results.BadRequest(new { r.Mensaje });
});

pedidos.MapGet("/mios", (ServicioPedidos servicio, ClaimsPrincipal u) =>
    servicio.HistorialCliente(ClienteId(u)));

app.MapGet("/api/reportes/dia", (ServicioPedidos servicio, IReloj reloj) =>
    servicio.ReporteDelDia(DateOnly.FromDateTime(reloj.Ahora)))
    .RequireAuthorization("Admin");

app.Run();

static int ClienteId(ClaimsPrincipal u) => int.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier)!);

record CredencialesDto(string? Usuario, string? Contrasena);

record NuevoPedidoDto(List<LineaPedido> Lineas, TipoEntrega TipoEntrega, string? Direccion);

/// <summary>Reloj de demostración: usa la fecha de hoy pero siempre a las 19:00.</summary>
class RelojDemo : IReloj
{
    public DateTime Ahora => DateTime.Today.AddHours(19).AddMinutes(DateTime.Now.Minute);
}

/// <summary>Expone Program a WebApplicationFactory (pruebas de integración).</summary>
public partial class Program;
