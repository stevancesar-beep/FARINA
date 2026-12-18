using Moq;
using Pizzeria.Core.Pedidos;

namespace Pizzeria.Tests.Pedidos;

/// <summary>Valores límite y tabla de decisión del módulo de pedidos.</summary>
public class ReglasPedidoTests
{
    private readonly Mock<IRepositorioPedidos> _repositorio = new();
    private readonly Mock<INotificador> _notificador = new();
    private readonly Mock<IReloj> _reloj = new();
    private readonly ServicioPedidos _servicio;

    public ReglasPedidoTests()
    {
        _reloj.Setup(r => r.Ahora).Returns(new DateTime(2026, 12, 10, 19, 0, 0));
        _repositorio.Setup(r => r.Guardar(It.IsAny<Pedido>())).Returns(10);
        _notificador.Setup(n => n.NotificarPedidoConfirmado(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<decimal>())).Returns(true);
        _servicio = new ServicioPedidos(_repositorio.Object, _notificador.Object, _reloj.Object);
    }

    // ---------- Valores límite: cantidad total de pizzas (válido de 1 a 20) ----------

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void CrearPedido_LimitesDeCantidad(int cantidad, bool esperado)
    {
        var lineas = new List<LineaPedido> { new("AME", Tamano.Personal, cantidad) };

        var resultado = _servicio.CrearPedido(1, lineas, TipoEntrega.RecojoEnLocal, null);

        Assert.Equal(esperado, resultado.Exito);
    }

    [Fact]
    public void CrearPedido_VariasLineasQueSumanMasDe20_EsRechazado()
    {
        var lineas = new List<LineaPedido> { new("AME", Tamano.Personal, 15), new("HAW", Tamano.Personal, 6) };

        var resultado = _servicio.CrearPedido(1, lineas, TipoEntrega.RecojoEnLocal, null);

        Assert.False(resultado.Exito);
        Assert.Equal("Máximo 20 pizzas por pedido", resultado.Mensaje);
    }

    // ---------- Valores límite: horario de atención (12:00 a 22:59) ----------

    [Theory]
    [InlineData(11, 59, false)]
    [InlineData(12, 0, true)]
    [InlineData(22, 59, true)]
    [InlineData(23, 0, false)]
    public void CrearPedido_LimitesDeHorario(int hora, int minuto, bool esperado)
    {
        _reloj.Setup(r => r.Ahora).Returns(new DateTime(2026, 12, 10, hora, minuto, 0));
        var lineas = new List<LineaPedido> { new("PEP", Tamano.Mediana, 1) };

        var resultado = _servicio.CrearPedido(1, lineas, TipoEntrega.RecojoEnLocal, null);

        Assert.Equal(esperado, resultado.Exito);
    }

    // ---------- Tabla de decisión: costo de delivery ----------
    // | Tipo de entrega | Subtotal >= 60 | Costo |
    // | Recojo en local | No             | 0     |
    // | Recojo en local | Sí             | 0     |
    // | Delivery        | No (59.99)     | 5     |
    // | Delivery        | Sí (60.00)     | 0     |

    [Theory]
    [InlineData(TipoEntrega.RecojoEnLocal, 30, 0)]
    [InlineData(TipoEntrega.RecojoEnLocal, 90, 0)]
    [InlineData(TipoEntrega.Delivery, 59.99, 5)]
    [InlineData(TipoEntrega.Delivery, 60, 0)]
    public void CalcularCostoDelivery_TablaDeDecision(TipoEntrega tipo, double subtotal, double costoEsperado)
    {
        var costo = ServicioPedidos.CalcularCostoDelivery(tipo, (decimal)subtotal);

        Assert.Equal((decimal)costoEsperado, costo);
    }

    [Fact]
    public void CrearPedido_DeliveryBajoElMinimo_SumaCostoDeEnvio()
    {
        // 1 Pepperoni mediana = 32 → delivery 5 → total 37
        var lineas = new List<LineaPedido> { new("PEP", Tamano.Mediana, 1) };

        var resultado = _servicio.CrearPedido(1, lineas, TipoEntrega.Delivery, "Av. Ejército 101");

        Assert.True(resultado.Exito);
        Assert.Equal(5m, resultado.Pedido!.CostoDelivery);
        Assert.Equal(37m, resultado.Pedido.Total);
        Assert.Equal("Av. Ejército 101", resultado.Pedido.Direccion);
    }

    // TDD ciclo 2 · Regla nueva: el delivery exige un pedido mínimo de S/ 20 (valor límite).
    [Theory]
    [InlineData("AME", 15, false)]   // 1 Americana personal = S/ 15: debajo del mínimo
    [InlineData("CHI", 20, true)]    // 1 Chiclayana personal = S/ 20: justo en el mínimo
    public void CrearPedido_DeliveryPedidoMinimo(string codigo, int subtotal, bool esperado)
    {
        // Arrange
        var lineas = new List<LineaPedido> { new(codigo, Tamano.Personal, 1) };

        // Act
        var resultado = _servicio.CrearPedido(1, lineas, TipoEntrega.Delivery, "Calle Mercaderes 200");

        // Assert
        Assert.Equal(esperado, resultado.Exito);
        if (!esperado)
        {
            Assert.Equal("El pedido mínimo para delivery es S/ 20.00", resultado.Mensaje);
            _repositorio.Verify(r => r.Guardar(It.IsAny<Pedido>()), Times.Never);
        }
        else
        {
            Assert.Equal(subtotal, resultado.Pedido!.Subtotal);
        }
    }

    [Fact]
    public void CrearPedido_RecojoEnLocalNoTienePedidoMinimo()
    {
        var lineas = new List<LineaPedido> { new("AME", Tamano.Personal, 1) };

        var resultado = _servicio.CrearPedido(1, lineas, TipoEntrega.RecojoEnLocal, null);

        Assert.True(resultado.Exito);
    }

    [Fact]
    public void CrearPedido_PizzaQueNoExiste_EsRechazado()
    {
        var lineas = new List<LineaPedido> { new("XYZ", Tamano.Mediana, 1) };

        var resultado = _servicio.CrearPedido(1, lineas, TipoEntrega.RecojoEnLocal, null);

        Assert.False(resultado.Exito);
        Assert.Equal("La pizza 'XYZ' no existe en el menú", resultado.Mensaje);
    }

    [Fact]
    public void CrearPedido_SiFallaLaNotificacion_ElPedidoIgualSeRegistra()
    {
        // Stub: forzamos que el servicio externo de notificaciones falle.
        _notificador.Setup(n => n.NotificarPedidoConfirmado(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<decimal>())).Returns(false);
        var lineas = new List<LineaPedido> { new("CHI", Tamano.Familiar, 1) };

        var resultado = _servicio.CrearPedido(1, lineas, TipoEntrega.RecojoEnLocal, null);

        Assert.True(resultado.Exito);
        Assert.Equal("Pedido #10 registrado, pero no se pudo enviar la notificación", resultado.Mensaje);
        _repositorio.Verify(r => r.Guardar(It.IsAny<Pedido>()), Times.Once);
    }
}
