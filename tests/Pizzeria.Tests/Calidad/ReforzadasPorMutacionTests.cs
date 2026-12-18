using Moq;
using Pizzeria.Core.Autenticacion;
using Pizzeria.Core.Infraestructura;
using Pizzeria.Core.Pedidos;

namespace Pizzeria.Tests.Calidad;

/// <summary>
/// Pruebas escritas a partir del análisis de mutación con Stryker.NET.
/// Cada una "mata" a un mutante que había sobrevivido: un cambio en el código que
/// ninguna prueba anterior detectaba, aunque la cobertura de líneas ya era del 96 %.
/// </summary>
public class ReforzadasPorMutacionTests
{
    private readonly Mock<INotificador> _notificador = new();
    private readonly Mock<IReloj> _reloj = new();

    public ReforzadasPorMutacionTests()
    {
        _reloj.Setup(r => r.Ahora).Returns(new DateTime(2026, 12, 10, 19, 0, 0));
        _notificador.Setup(n => n.NotificarPedidoConfirmado(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<decimal>())).Returns(true);
    }

    private ServicioPedidos ServicioCon(IRepositorioPedidos repositorio) => new(repositorio, _notificador.Object, _reloj.Object);

    private static LineaPedido[] L(params (string codigo, int cantidad)[] datos) =>
        datos.Select(d => new LineaPedido(d.codigo, Tamano.Mediana, d.cantidad)).ToArray();

    // Mutante: borrar "_repositorio.Actualizar(pedido)" en CancelarPedido → la cancelación no se guardaba.
    [Fact]
    public void CancelarPedido_GuardaElCambioEnElRepositorio()
    {
        // Arrange
        var repositorio = new Mock<IRepositorioPedidos>();
        repositorio.Setup(r => r.Buscar(5)).Returns(new Pedido { Id = 5, ClienteId = 7 });

        // Act
        var resultado = ServicioCon(repositorio.Object).CancelarPedido(5, 7);

        // Assert
        Assert.Equal("Pedido #5 cancelado", resultado.Mensaje);
        repositorio.Verify(r => r.Actualizar(It.Is<Pedido>(p => p.Id == 5 && p.Estado == EstadoPedido.Cancelado)), Times.Once);
    }

    // Mutante: el mensaje de éxito se reemplazaba por el de "no se pudo notificar" (o por "").
    [Fact]
    public void CrearPedido_ConNotificacion_ElMensajeConfirmaElNumeroYElTotal()
    {
        var repositorio = new Mock<IRepositorioPedidos>();
        repositorio.Setup(r => r.Guardar(It.IsAny<Pedido>())).Returns(12);

        var resultado = ServicioCon(repositorio.Object).CrearPedido(7, L(("AME", 2)), TipoEntrega.RecojoEnLocal, null);

        Assert.StartsWith("Pedido #12 registrado. Total: S/ 56", resultado.Mensaje);
    }

    [Fact]
    public void CrearPedido_MensajesDeError_SonLosQueVeElCliente()
    {
        var servicio = ServicioCon(new RepositorioPedidosEnMemoria());
        _reloj.Setup(r => r.Ahora).Returns(new DateTime(2026, 12, 10, 23, 0, 0));
        Assert.Equal("Fuera del horario de atención (12:00 a 22:59)",
            servicio.CrearPedido(1, L(("AME", 1)), TipoEntrega.RecojoEnLocal, null).Mensaje);

        _reloj.Setup(r => r.Ahora).Returns(new DateTime(2026, 12, 10, 19, 0, 0));
        Assert.Equal("La cantidad de cada pizza debe ser al menos 1",
            servicio.CrearPedido(1, L(("AME", 0)), TipoEntrega.RecojoEnLocal, null).Mensaje);
    }

    // Mutantes: "==" por "!=" en los contadores de delivery y recojo del reporte.
    [Fact]
    public void ReporteDelDia_CuentaDeliveryYRecojoPorSeparado()
    {
        var servicio = ServicioCon(new RepositorioPedidosEnMemoria());
        servicio.CrearPedido(1, L(("PEP", 1)), TipoEntrega.Delivery, "Calle 1");
        servicio.CrearPedido(2, L(("PEP", 1)), TipoEntrega.Delivery, "Calle 2");
        servicio.CrearPedido(3, L(("AME", 1)), TipoEntrega.RecojoEnLocal, null);

        var reporte = servicio.ReporteDelDia(new DateOnly(2026, 12, 10));

        Assert.Equal(2, reporte.PedidosDelivery);
        Assert.Equal(1, reporte.PedidosLocal);
    }

    // Mutante: Sum() por Max() → la más vendida se calculaba con la línea más grande, no con el total.
    [Fact]
    public void ReporteDelDia_MasVendida_SumaLasCantidadesDeTodasLasLineas()
    {
        var servicio = ServicioCon(new RepositorioPedidosEnMemoria());
        servicio.CrearPedido(1, L(("AME", 1), ("AME", 1), ("AME", 1)), TipoEntrega.RecojoEnLocal, null); // 3 Americanas en 3 líneas
        servicio.CrearPedido(2, L(("HAW", 2)), TipoEntrega.RecojoEnLocal, null);                        // 2 Hawaianas en 1 línea

        Assert.Equal("Americana", servicio.ReporteDelDia(new DateOnly(2026, 12, 10)).PizzaMasVendida);
    }

    // Mutante: ThenBy por ThenByDescending → con empate, el resultado dependía del orden.
    [Fact]
    public void ReporteDelDia_MasVendida_ConEmpate_GanaElCodigoAlfabeticamentePrimero()
    {
        var servicio = ServicioCon(new RepositorioPedidosEnMemoria());
        servicio.CrearPedido(1, L(("HAW", 2)), TipoEntrega.RecojoEnLocal, null);
        servicio.CrearPedido(2, L(("AME", 2)), TipoEntrega.RecojoEnLocal, null);

        Assert.Equal("Americana", servicio.ReporteDelDia(new DateOnly(2026, 12, 10)).PizzaMasVendida);
    }

    // Mutante: ThenByDescending(Id) por ThenBy(Id) → pedidos a la misma hora salían en otro orden.
    [Fact]
    public void HistorialCliente_PedidosALaMismaHora_ElUltimoRegistradoVaPrimero()
    {
        var servicio = ServicioCon(new RepositorioPedidosEnMemoria());
        var primero = servicio.CrearPedido(1, L(("AME", 1)), TipoEntrega.RecojoEnLocal, null).Pedido!;
        var segundo = servicio.CrearPedido(1, L(("HAW", 1)), TipoEntrega.RecojoEnLocal, null).Pedido!;

        Assert.Equal(new[] { segundo.Id, primero.Id }, servicio.HistorialCliente(1).Select(p => p.Id));
    }

    // Mutantes: "_siguienteId++" por "_siguienteId--" en los repositorios en memoria.
    [Fact]
    public void Repositorios_AsignanIdsCorrelativosDesdeUno()
    {
        var pedidos = new RepositorioPedidosEnMemoria();
        var usuarios = new RepositorioUsuariosEnMemoria();

        var idsPedidos = Enumerable.Range(0, 3).Select(_ => pedidos.Guardar(new Pedido())).ToArray();
        var u1 = new Usuario { NombreUsuario = "ana" };
        var u2 = new Usuario { NombreUsuario = "beto" };
        usuarios.Agregar(u1);
        usuarios.Agregar(u2);

        Assert.Equal(new[] { 1, 2, 3 }, idsPedidos);
        Assert.Equal((1, 2), (u1.Id, u2.Id));
    }

    // Mutante: FirstOrDefault() por First() → buscar un pedido inexistente lanzaba una excepción.
    [Fact]
    public void RepositorioPedidos_BuscarUnIdQueNoExiste_DevuelveNull()
    {
        Assert.Null(new RepositorioPedidosEnMemoria().Buscar(999));
    }

    // Sin cobertura antes: Sum() por Max() en CantidadPizzas.
    [Fact]
    public void Pedido_CantidadPizzas_SumaTodasLasLineas()
    {
        var pedido = new Pedido { Lineas = L(("AME", 2), ("HAW", 3)).ToList() };

        Assert.Equal(5, pedido.CantidadPizzas);
    }

    // Sin cobertura antes: un hash guardado con formato inválido no debe validar ninguna contraseña.
    [Theory]
    [InlineData("hash-sin-separador")]
    [InlineData("a:b:c")]
    public void Hasher_HashConFormatoInvalido_NoVerifica(string hashCorrupto)
    {
        Assert.False(new HasherSha256().Verificar("Farina2026", hashCorrupto));
    }

    // Mutantes de texto: los mensajes que lee el usuario también son requisitos (heurística 9 de Nielsen).
    [Theory]
    [InlineData(null, "El nombre de usuario es obligatorio")]
    [InlineData("juan perez", "El nombre de usuario solo puede tener letras y números")]
    [InlineData("abc", "El nombre de usuario debe tener entre 4 y 15 caracteres")]
    public void ValidarNombreUsuario_MensajesDeError(string? nombre, string mensaje)
    {
        Assert.Equal(mensaje, ServicioAutenticacion.ValidarNombreUsuario(nombre).Mensaje);
    }

    [Fact]
    public void ValidarContrasena_Corta_MensajeIndicaElRango()
    {
        Assert.Equal("La contraseña debe tener entre 8 y 20 caracteres", ServicioAutenticacion.ValidarContrasena("Abc1").Mensaje);
    }

    [Fact]
    public void Registrar_DatosValidos_ConfirmaLaCreacion()
    {
        var servicio = new ServicioAutenticacion(new RepositorioUsuariosEnMemoria(), new HasherSha256());

        Assert.Equal("Cuenta creada correctamente", servicio.Registrar("lucia", "Pizza2026x").Mensaje);
    }

    // Mutantes en Menu: nombres vacíos. El nombre aparece en la carta, el carrito y el reporte.
    [Theory]
    [InlineData("AME", "Americana", 15, 28, 40)]
    [InlineData("HAW", "Hawaiana", 17, 31, 44)]
    [InlineData("PEP", "Pepperoni", 18, 32, 46)]
    [InlineData("VEG", "Vegetariana", 16, 30, 42)]
    [InlineData("CHI", "Chiclayana", 20, 36, 52)]
    public void Menu_NombresYPreciosDeLaCarta(string codigo, string nombre, decimal personal, decimal mediana, decimal familiar)
    {
        var pizza = Menu.Buscar(codigo)!;

        Assert.Equal((nombre, personal, mediana, familiar), (pizza.Nombre, pizza.PrecioPersonal, pizza.PrecioMediana, pizza.PrecioFamiliar));
    }
}
