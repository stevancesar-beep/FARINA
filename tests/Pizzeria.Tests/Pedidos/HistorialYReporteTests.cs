using Moq;
using Pizzeria.Core.Infraestructura;
using Pizzeria.Core.Pedidos;

namespace Pizzeria.Tests.Pedidos;

/// <summary>
/// Aquí usamos un FAKE: RepositorioPedidosEnMemoria es una implementación real pero simplificada
/// (guarda en una lista en vez de una base de datos). Diferencia con lo visto en clase:
///  - Stub: solo devuelve respuestas preparadas (Setup ... Returns).
///  - Mock: además verificamos cómo fue usado (Verify).
///  - Fake: implementación que funciona de verdad, pero liviana (como esta lista en memoria).
/// </summary>
public class HistorialYReporteTests
{
    private readonly RepositorioPedidosEnMemoria _repositorio = new();
    private readonly Mock<INotificador> _notificador = new();
    private readonly Mock<IReloj> _reloj = new();
    private readonly ServicioPedidos _servicio;

    public HistorialYReporteTests()
    {
        _notificador.Setup(n => n.NotificarPedidoConfirmado(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<decimal>())).Returns(true);
        _servicio = new ServicioPedidos(_repositorio, _notificador.Object, _reloj.Object);
    }

    private Pedido Pedir(int clienteId, DateTime cuando, TipoEntrega tipo, params LineaPedido[] lineas)
    {
        _reloj.Setup(r => r.Ahora).Returns(cuando);
        return _servicio.CrearPedido(clienteId, lineas, tipo, tipo == TipoEntrega.Delivery ? "Calle Mercaderes 200" : null).Pedido!;
    }

    [Fact]
    public void HistorialCliente_DevuelveSoloSusPedidos_DelMasRecienteAlMasAntiguo()
    {
        var primero = Pedir(1, new DateTime(2026, 12, 9, 13, 0, 0), TipoEntrega.RecojoEnLocal, new LineaPedido("AME", Tamano.Personal, 1));
        Pedir(2, new DateTime(2026, 12, 9, 14, 0, 0), TipoEntrega.RecojoEnLocal, new LineaPedido("HAW", Tamano.Personal, 1));
        var segundo = Pedir(1, new DateTime(2026, 12, 10, 20, 0, 0), TipoEntrega.RecojoEnLocal, new LineaPedido("VEG", Tamano.Personal, 1));

        var historial = _servicio.HistorialCliente(1);

        Assert.Equal(new[] { segundo.Id, primero.Id }, historial.Select(p => p.Id));
    }

    [Fact]
    public void HistorialCliente_ConMasDe20Pedidos_DevuelveSoloLosUltimos20()
    {
        // Arrange: 25 pedidos del mismo cliente, uno por minuto
        var inicio = new DateTime(2026, 12, 10, 13, 0, 0);
        var ids = Enumerable.Range(0, 25)
            .Select(i => Pedir(1, inicio.AddMinutes(i), TipoEntrega.RecojoEnLocal, new LineaPedido("AME", Tamano.Personal, 1)).Id)
            .ToList();

        // Act
        var historial = _servicio.HistorialCliente(1);

        // Assert: 20 pedidos, empezando por el más reciente
        Assert.Equal(ServicioPedidos.MaxHistorial, historial.Count);
        Assert.Equal(ids.Last(), historial.First().Id);
        Assert.DoesNotContain(ids.First(), historial.Select(p => p.Id));
    }

    [Fact]
    public void RepositorioEnMemoria_GuardadoConcurrente_NoPierdeNiRepiteIds()
    {
        // Simula a muchos clientes pidiendo a la vez (lo que hizo JMeter en la prueba de estrés).
        var repositorio = new RepositorioPedidosEnMemoria();

        Parallel.For(0, 2000, i =>
            repositorio.Guardar(new Pedido { ClienteId = i % 10, Fecha = new DateTime(2026, 12, 10, 19, 0, 0) }));

        var todos = repositorio.ListarPorFecha(new DateOnly(2026, 12, 10));
        Assert.Equal(2000, todos.Count);
        Assert.Equal(2000, todos.Select(p => p.Id).Distinct().Count());
    }

    [Fact]
    public void ReporteDelDia_SumaVentasYExcluyeCancelados()
    {
        var hoy = new DateTime(2026, 12, 10, 19, 0, 0);
        Pedir(1, hoy, TipoEntrega.RecojoEnLocal, new LineaPedido("PEP", Tamano.Mediana, 2));                // 64
        Pedir(2, hoy, TipoEntrega.Delivery, new LineaPedido("AME", Tamano.Mediana, 1));                    // 28 + 5 = 33
        var cancelado = Pedir(3, hoy, TipoEntrega.RecojoEnLocal, new LineaPedido("CHI", Tamano.Familiar, 5)); // se cancela
        Pedir(4, hoy.AddDays(-1), TipoEntrega.RecojoEnLocal, new LineaPedido("HAW", Tamano.Personal, 1));  // otro día
        _servicio.CancelarPedido(cancelado.Id, 3);

        var reporte = _servicio.ReporteDelDia(new DateOnly(2026, 12, 10));

        Assert.Equal(2, reporte.CantidadPedidos);
        Assert.Equal(1, reporte.PedidosCancelados);
        Assert.Equal(97m, reporte.TotalVendido);
        Assert.Equal(1, reporte.PedidosDelivery);
        Assert.Equal(1, reporte.PedidosLocal);
        Assert.Equal("Pepperoni", reporte.PizzaMasVendida);
    }

    [Fact]
    public void ReporteDelDia_SinPedidos_DevuelveCeros()
    {
        var reporte = _servicio.ReporteDelDia(new DateOnly(2026, 12, 10));

        Assert.Equal(0, reporte.CantidadPedidos);
        Assert.Equal(0m, reporte.TotalVendido);
        Assert.Null(reporte.PizzaMasVendida);
    }

    [Fact]
    public void CancelarPedido_Registrado_PasaACancelado()
    {
        var pedido = Pedir(1, new DateTime(2026, 12, 10, 19, 0, 0), TipoEntrega.RecojoEnLocal, new LineaPedido("AME", Tamano.Personal, 1));

        var resultado = _servicio.CancelarPedido(pedido.Id, 1);

        Assert.True(resultado.Exito);
        Assert.Equal(EstadoPedido.Cancelado, _repositorio.Buscar(pedido.Id)!.Estado);
    }

    [Fact]
    public void CancelarPedido_YaCancelado_EsRechazado()
    {
        var pedido = Pedir(1, new DateTime(2026, 12, 10, 19, 0, 0), TipoEntrega.RecojoEnLocal, new LineaPedido("AME", Tamano.Personal, 1));
        _servicio.CancelarPedido(pedido.Id, 1);

        var resultado = _servicio.CancelarPedido(pedido.Id, 1);

        Assert.False(resultado.Exito);
        Assert.Equal("El pedido ya fue cancelado", resultado.Mensaje);
    }

    [Fact]
    public void CancelarPedido_DeOtroCliente_NoSeEncuentra()
    {
        var pedido = Pedir(1, new DateTime(2026, 12, 10, 19, 0, 0), TipoEntrega.RecojoEnLocal, new LineaPedido("AME", Tamano.Personal, 1));

        var resultado = _servicio.CancelarPedido(pedido.Id, 99);

        Assert.False(resultado.Exito);
        Assert.Equal("Pedido no encontrado", resultado.Mensaje);
    }
}
