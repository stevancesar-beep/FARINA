using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Pizzeria.Tests.Integracion;

/// <summary>Pruebas de sistema por la API: el flujo completo que hace un cliente desde el navegador.</summary>
public class FlujoPedidoApiTests
{
    [Fact]
    public async Task FlujoCompleto_RegistroLoginPedidoHistorialCancelarYReporte()
    {
        // Arrange
        using var fabrica = new FabricaFarina();
        var cliente = await fabrica.ClienteNuevo("diego2026");
        var admin = await fabrica.NavegadorConSesion("admin", "Admin123");

        // Act 1: pedido delivery de 2 Pepperoni medianas (2 × 32 = 64 ≥ 60 → envío gratis)
        var respuesta = await cliente.PostAsJsonAsync("/api/pedidos", new
        {
            lineas = new[] { new { codigoPizza = "PEP", tamano = "Mediana", cantidad = 2 } },
            tipoEntrega = "Delivery",
            direccion = "Calle Mercaderes 120"
        });
        var pedido = (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pedido");

        // Assert 1
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(64m, pedido.GetProperty("total").GetDecimal());
        Assert.Equal(0m, pedido.GetProperty("costoDelivery").GetDecimal());

        // Act 2: aparece en su historial y lo cancela
        var historial = await cliente.GetFromJsonAsync<JsonElement>("/api/pedidos/mios");
        var cancelar = await cliente.PostAsync($"/api/pedidos/{pedido.GetProperty("id").GetInt32()}/cancelar", null);
        var reporte = await admin.GetFromJsonAsync<JsonElement>("/api/reportes/dia");

        // Assert 2: el reporte del administrador excluye el pedido cancelado
        Assert.Equal(1, historial.GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, cancelar.StatusCode);
        Assert.Equal(0, reporte.GetProperty("cantidadPedidos").GetInt32());
        Assert.Equal(1, reporte.GetProperty("pedidosCancelados").GetInt32());
    }

    [Fact]
    public async Task Delivery_BajoElMinimo_RespondeBadRequestConElMensaje()
    {
        using var fabrica = new FabricaFarina();
        var cliente = await fabrica.NavegadorConSesion("cliente", "Farina2026");

        var respuesta = await cliente.PostAsJsonAsync("/api/pedidos", new
        {
            lineas = new[] { new { codigoPizza = "AME", tamano = "Personal", cantidad = 1 } },
            tipoEntrega = "Delivery",
            direccion = "Av. Ejército 101"
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("mínimo para delivery", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Registro_ContrasenaQueContieneElUsuario_EsRechazado()
    {
        using var fabrica = new FabricaFarina();

        var respuesta = await fabrica.NuevoNavegador().PostAsJsonAsync("/api/registro", new { usuario = "maria", contrasena = "Maria2026" });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Menu_EsPublicoYTieneLasCincoPizzas()
    {
        using var fabrica = new FabricaFarina();

        var menu = await fabrica.NuevoNavegador().GetFromJsonAsync<JsonElement>("/api/menu");

        Assert.Equal(5, menu.GetArrayLength());
    }
}
