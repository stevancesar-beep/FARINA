using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Pizzeria.Tests.Integracion;

/// <summary>
/// Regresión automática de los hallazgos de seguridad (OWASP Top 10).
/// Antes se verificaban a mano con PowerShell; ahora el pipeline los comprueba en cada push.
/// </summary>
public class SeguridadApiTests
{
    private static object PedidoDelivery(string direccion = "Av. Ejército 101") => new
    {
        lineas = new[] { new { codigoPizza = "PEP", tamano = "Mediana", cantidad = 1 } },
        tipoEntrega = "Delivery",
        direccion
    };

    [Theory]
    [InlineData("GET", "/api/pedidos/mios")]
    [InlineData("POST", "/api/pedidos")]
    [InlineData("GET", "/api/reportes/dia")]
    [InlineData("GET", "/api/sesion")]
    public async Task RutaProtegida_SinSesion_Responde401(string metodo, string ruta)
    {
        // Arrange
        using var fabrica = new FabricaFarina();
        var navegador = fabrica.NuevoNavegador();

        // Act
        var respuesta = await navegador.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), ruta)
        {
            Content = metodo == "POST" ? JsonContent.Create(PedidoDelivery()) : null
        });

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task ReporteDelDia_ComoCliente_Responde403()   // A01: control de acceso por rol
    {
        using var fabrica = new FabricaFarina();
        var cliente = await fabrica.NavegadorConSesion("cliente", "Farina2026");

        var respuesta = await cliente.GetAsync("/api/reportes/dia");

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task ReporteDelDia_ComoAdministrador_Responde200()
    {
        using var fabrica = new FabricaFarina();
        var admin = await fabrica.NavegadorConSesion("admin", "Admin123");

        var respuesta = await admin.GetAsync("/api/reportes/dia");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public async Task Pedido_ClienteIdEnviadoPorElNavegador_SeIgnora()   // D-02 (IDOR)
    {
        // Arrange: "ana" intenta crear un pedido a nombre del cliente 1 mandando clienteId en el cuerpo
        using var fabrica = new FabricaFarina();
        var ana = await fabrica.ClienteNuevo("ana2026");
        var cuerpo = new
        {
            clienteId = 1,
            lineas = new[] { new { codigoPizza = "AME", tamano = "Mediana", cantidad = 1 } },
            tipoEntrega = "RecojoEnLocal"
        };

        // Act
        var respuesta = await ana.PostAsJsonAsync("/api/pedidos", cuerpo);
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();

        // Assert: el pedido queda a nombre de la sesión de ana, no del cliente 1
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.NotEqual(1, json.GetProperty("pedido").GetProperty("clienteId").GetInt32());
    }

    [Fact]
    public async Task Pedido_DeOtroCliente_NoSePuedeVerNiCancelar()   // D-02 (IDOR)
    {
        // Arrange
        using var fabrica = new FabricaFarina();
        var ana = await fabrica.ClienteNuevo("ana2026");
        var beto = await fabrica.ClienteNuevo("beto2026");
        var creado = await (await ana.PostAsJsonAsync("/api/pedidos", PedidoDelivery())).Content.ReadFromJsonAsync<JsonElement>();
        var idDeAna = creado.GetProperty("pedido").GetProperty("id").GetInt32();

        // Act
        var cancelar = await beto.PostAsync($"/api/pedidos/{idDeAna}/cancelar", null);
        var historialDeBeto = await beto.GetFromJsonAsync<JsonElement>("/api/pedidos/mios");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, cancelar.StatusCode);
        Assert.Equal(0, historialDeBeto.GetArrayLength());
    }

    [Fact]
    public async Task Login_TresIntentosFallidos_BloqueaLaCuentaAunConLaContrasenaCorrecta()   // A07
    {
        using var fabrica = new FabricaFarina();
        await fabrica.ClienteNuevo("carla2026");
        var atacante = fabrica.NuevoNavegador();

        for (var i = 0; i < 3; i++)
        {
            await atacante.PostAsJsonAsync("/api/login", new { usuario = "carla2026", contrasena = "Adivina123" });
        }
        var conLaCorrecta = await atacante.PostAsJsonAsync("/api/login", new { usuario = "carla2026", contrasena = "Pizza2026x" });

        Assert.Equal(HttpStatusCode.BadRequest, conLaCorrecta.StatusCode);
        Assert.Contains("bloqueada", await conLaCorrecta.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_UsuarioInexistenteYContrasenaIncorrecta_DanElMismoMensaje()   // no revelar qué usuarios existen
    {
        using var fabrica = new FabricaFarina();
        var navegador = fabrica.NuevoNavegador();

        var noExiste = await navegador.PostAsJsonAsync("/api/login", new { usuario = "fantasma", contrasena = "Algo12345" });
        var malaClave = await navegador.PostAsJsonAsync("/api/login", new { usuario = "cliente", contrasena = "Algo12345" });

        Assert.Equal(await noExiste.Content.ReadAsStringAsync(), await malaClave.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_CookieDeSesion_EsHttpOnlyYSameSiteStrict()
    {
        using var fabrica = new FabricaFarina();
        var navegador = fabrica.NuevoNavegador();

        var respuesta = await navegador.PostAsJsonAsync("/api/login", new { usuario = "cliente", contrasena = "Farina2026" });
        var cookie = respuesta.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("farina.sesion="));

        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/api/menu")]
    public async Task Respuestas_IncluyenLasCabecerasDeSeguridad(string ruta)   // A05 (alertas de ZAP)
    {
        using var fabrica = new FabricaFarina();
        var respuesta = await fabrica.NuevoNavegador().GetAsync(ruta);

        var csp = respuesta.Headers.GetValues("Content-Security-Policy").Single();
        Assert.DoesNotContain("unsafe-inline", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
        Assert.Equal("DENY", respuesta.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("nosniff", respuesta.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task PaginaPrincipal_NoTieneScriptsNiEstilosEnLinea()   // requisito de la CSP estricta
    {
        using var fabrica = new FabricaFarina();
        var html = await fabrica.NuevoNavegador().GetStringAsync("/");

        Assert.DoesNotContain("<style", html);
        Assert.DoesNotContain("style=\"", html);
        Assert.DoesNotContain("onclick", html);
        Assert.DoesNotMatch(@"<script(?![^>]*\bsrc=)[^>]*>", html);
        Assert.DoesNotContain("<!--", html);
    }
}
