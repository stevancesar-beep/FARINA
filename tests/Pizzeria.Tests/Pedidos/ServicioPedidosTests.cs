using Moq;
using Pizzeria.Core.Pedidos;

namespace Pizzeria.Tests.Pedidos;

/// <summary>
/// Pruebas del módulo central. Las tres dependencias externas se reemplazan con Moq:
///  - IRepositorioPedidos (base de datos)
///  - INotificador (correo/WhatsApp)
///  - IReloj (la hora: así probamos el horario sin esperar a que sea de noche)
/// </summary>
public class ServicioPedidosTests
{
    private readonly Mock<IRepositorioPedidos> _repositorio = new();
    private readonly Mock<INotificador> _notificador = new();
    private readonly Mock<IReloj> _reloj = new();
    private readonly ServicioPedidos _servicio;

    public ServicioPedidosTests()
    {
        _reloj.Setup(r => r.Ahora).Returns(new DateTime(2026, 12, 10, 19, 0, 0));
        _repositorio.Setup(r => r.Guardar(It.IsAny<Pedido>())).Returns(1);
        _notificador.Setup(n => n.NotificarPedidoConfirmado(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<decimal>())).Returns(true);
        _servicio = new ServicioPedidos(_repositorio.Object, _notificador.Object, _reloj.Object);
    }

    private static List<LineaPedido> Lineas(params (string codigo, Tamano tamano, int cantidad)[] datos) =>
        datos.Select(d => new LineaPedido(d.codigo, d.tamano, d.cantidad)).ToList();

    [Fact]
    public void CrearPedido_RecojoEnLocalValido_SeRegistraYNotifica()
    {
        // Arrange: 2 Americanas medianas = 2 × 28 = 56
        var lineas = Lineas(("AME", Tamano.Mediana, 2));

        // Act
        var resultado = _servicio.CrearPedido(7, lineas, TipoEntrega.RecojoEnLocal, null);

        // Assert
        Assert.True(resultado.Exito);
        Assert.Equal(56m, resultado.Pedido!.Total);
        Assert.Equal(0m, resultado.Pedido.CostoDelivery);
        _repositorio.Verify(r => r.Guardar(It.IsAny<Pedido>()), Times.Once);
        _notificador.Verify(n => n.NotificarPedidoConfirmado(7, 1, 56m), Times.Once);
    }

    [Fact]
    public void CrearPedido_SinLineas_EsRechazado()
    {
        var resultado = _servicio.CrearPedido(7, new List<LineaPedido>(), TipoEntrega.RecojoEnLocal, null);

        Assert.False(resultado.Exito);
        Assert.Equal("El pedido debe tener al menos una pizza", resultado.Mensaje);
        _repositorio.Verify(r => r.Guardar(It.IsAny<Pedido>()), Times.Never);
    }

    [Fact]
    public void CrearPedido_DeliverySinDireccion_EsRechazado()
    {
        var resultado = _servicio.CrearPedido(7, Lineas(("PEP", Tamano.Familiar, 1)), TipoEntrega.Delivery, "  ");

        Assert.False(resultado.Exito);
        Assert.Equal("La dirección es obligatoria para delivery", resultado.Mensaje);
    }
}
