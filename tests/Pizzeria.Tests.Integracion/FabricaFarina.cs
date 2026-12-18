using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Pizzeria.Core.Pedidos;

namespace Pizzeria.Tests.Integracion;

/// <summary>
/// Levanta la API completa en memoria (sin abrir puertos): mismos endpoints, middleware de seguridad,
/// autenticación con cookie y autorización por rol que en producción.
/// Solo se cambia el reloj por uno fijo a las 19:00 para que las pruebas no dependan de la hora real.
/// </summary>
public class FabricaFarina : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(servicios =>
        {
            servicios.AddSingleton<IReloj>(new RelojFijo(DateTime.Today.AddHours(19)));
        });
    }

    /// <summary>Cliente HTTP que guarda la cookie de sesión, como un navegador.</summary>
    public HttpClient NuevoNavegador() =>
        CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });

    public async Task<HttpClient> NavegadorConSesion(string usuario, string contrasena)
    {
        var navegador = NuevoNavegador();
        var respuesta = await navegador.PostAsJsonAsync("/api/login", new { usuario, contrasena });
        respuesta.EnsureSuccessStatusCode();
        return navegador;
    }

    public async Task<HttpClient> ClienteNuevo(string usuario)
    {
        var navegador = NuevoNavegador();
        (await navegador.PostAsJsonAsync("/api/registro", new { usuario, contrasena = "Pizza2026x" })).EnsureSuccessStatusCode();
        (await navegador.PostAsJsonAsync("/api/login", new { usuario, contrasena = "Pizza2026x" })).EnsureSuccessStatusCode();
        return navegador;
    }

    private sealed class RelojFijo(DateTime ahora) : IReloj
    {
        public DateTime Ahora => ahora;
    }
}
