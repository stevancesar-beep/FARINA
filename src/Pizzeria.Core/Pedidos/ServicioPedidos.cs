namespace Pizzeria.Core.Pedidos;

/// <summary>
/// MÓDULO 2 · PEDIDOS (módulo central)
/// Reglas de negocio:
///  - Solo se aceptan pedidos en horario de atención: de 12:00 a 22:59.
///  - El pedido debe tener al menos una línea, y cada pizza debe existir en el menú.
///  - Cada línea debe tener cantidad 1 o más; el pedido completo, entre 1 y 20 pizzas.
///  - Delivery exige dirección y un pedido mínimo de S/ 20.00.
///  - Delivery cuesta S/ 5.00, gratis si el subtotal es de S/ 60.00 o más. Recojo en local: sin costo.
///  - Al confirmar se notifica al cliente; si la notificación falla, el pedido igual queda registrado.
///  - Solo se puede cancelar un pedido en estado Registrado.
/// </summary>
public class ServicioPedidos
{
    public const int MinPizzas = 1;
    public const int MaxPizzas = 20;
    public const decimal CostoDelivery = 5m;
    public const decimal MinimoDeliveryGratis = 60m;
    public const decimal MinimoDelivery = 20m;
    public const int HoraApertura = 12;
    public const int HoraCierre = 23;

    private readonly IRepositorioPedidos _repositorio;
    private readonly INotificador _notificador;
    private readonly IReloj _reloj;

    public ServicioPedidos(IRepositorioPedidos repositorio, INotificador notificador, IReloj reloj)
    {
        _repositorio = repositorio;
        _notificador = notificador;
        _reloj = reloj;
    }

    public ResultadoPedido CrearPedido(int clienteId, IList<LineaPedido>? lineas, TipoEntrega tipoEntrega, string? direccion)
    {
        var ahora = _reloj.Ahora;
        if (ahora.Hour < HoraApertura || ahora.Hour >= HoraCierre)
        {
            return new ResultadoPedido(false, "Fuera del horario de atención (12:00 a 23:00)");
        }

        if (lineas is null || lineas.Count == 0)
        {
            return new ResultadoPedido(false, "El pedido debe tener al menos una pizza");
        }

        decimal subtotal = 0;
        foreach (var linea in lineas)
        {
            var pizza = Menu.Buscar(linea.CodigoPizza);
            if (pizza is null)
            {
                return new ResultadoPedido(false, $"La pizza '{linea.CodigoPizza}' no existe en el menú");
            }

            if (linea.Cantidad < 1)
            {
                return new ResultadoPedido(false, "La cantidad de cada pizza debe ser al menos 1");
            }

            subtotal += pizza.Precio(linea.Tamano) * linea.Cantidad;
        }

        var totalPizzas = lineas.Sum(l => l.Cantidad);
        if (totalPizzas > MaxPizzas)
        {
            return new ResultadoPedido(false, $"Máximo {MaxPizzas} pizzas por pedido");
        }

        var errorEntrega = ValidarEntrega(tipoEntrega, direccion, subtotal);
        if (errorEntrega is not null)
        {
            return new ResultadoPedido(false, errorEntrega);
        }

        var pedido = new Pedido
        {
            ClienteId = clienteId,
            Lineas = lineas.ToList(),
            TipoEntrega = tipoEntrega,
            Direccion = tipoEntrega == TipoEntrega.Delivery ? direccion!.Trim() : null,
            Subtotal = subtotal,
            CostoDelivery = CalcularCostoDelivery(tipoEntrega, subtotal),
            Fecha = ahora
        };

        pedido.Id = _repositorio.Guardar(pedido);

        var notificado = _notificador.NotificarPedidoConfirmado(clienteId, pedido.Id, pedido.Total);
        var mensaje = notificado
            ? $"Pedido #{pedido.Id} registrado. Total: S/ {pedido.Total:0.00}"
            : $"Pedido #{pedido.Id} registrado, pero no se pudo enviar la notificación";

        return new ResultadoPedido(true, mensaje, pedido);
    }

    /// <summary>Reglas propias del delivery. Devuelve el mensaje de error, o null si todo está bien.</summary>
    private static string? ValidarEntrega(TipoEntrega tipoEntrega, string? direccion, decimal subtotal)
    {
        if (tipoEntrega != TipoEntrega.Delivery)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(direccion))
        {
            return "La dirección es obligatoria para delivery";
        }

        if (subtotal < MinimoDelivery)
        {
            return $"El pedido mínimo para delivery es S/ {MinimoDelivery.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";
        }

        return null;
    }

    public static decimal CalcularCostoDelivery(TipoEntrega tipoEntrega, decimal subtotal)
    {
        if (tipoEntrega == TipoEntrega.RecojoEnLocal)
        {
            return 0m;
        }

        return subtotal >= MinimoDeliveryGratis ? 0m : CostoDelivery;
    }

    public ResultadoPedido CancelarPedido(int pedidoId, int clienteId)
    {
        var pedido = _repositorio.Buscar(pedidoId);
        if (pedido is null || pedido.ClienteId != clienteId)
        {
            return new ResultadoPedido(false, "Pedido no encontrado");
        }

        if (pedido.Estado != EstadoPedido.Registrado)
        {
            return new ResultadoPedido(false, "El pedido ya fue cancelado");
        }

        pedido.Estado = EstadoPedido.Cancelado;
        _repositorio.Actualizar(pedido);
        return new ResultadoPedido(true, $"Pedido #{pedido.Id} cancelado", pedido);
    }

    public const int MaxHistorial = 20;

    /// <summary>
    /// Listado: los últimos pedidos de un cliente, del más reciente al más antiguo.
    /// Se limita a <see cref="MaxHistorial"/> para que la respuesta no crezca sin control
    /// (hallazgo de la prueba de estrés con JMeter).
    /// </summary>
    public IReadOnlyList<Pedido> HistorialCliente(int clienteId) =>
        _repositorio.ListarPorCliente(clienteId)
            .OrderByDescending(p => p.Fecha)
            .ThenByDescending(p => p.Id)
            .Take(MaxHistorial)
            .ToList();

    /// <summary>Reporte: resumen de ventas de un día (para el administrador del local).</summary>
    public ResumenDelDia ReporteDelDia(DateOnly fecha)
    {
        var pedidos = _repositorio.ListarPorFecha(fecha);
        var validos = pedidos.Where(p => p.Estado == EstadoPedido.Registrado).ToList();

        var pizzaMasVendida = validos
            .SelectMany(p => p.Lineas)
            .GroupBy(l => l.CodigoPizza.ToUpperInvariant())
            .Select(g => new { Codigo = g.Key, Cantidad = g.Sum(l => l.Cantidad) })
            .OrderByDescending(x => x.Cantidad)
            .ThenBy(x => x.Codigo)
            .FirstOrDefault();

        return new ResumenDelDia(
            fecha,
            validos.Count,
            pedidos.Count - validos.Count,
            validos.Sum(p => p.Total),
            validos.Count(p => p.TipoEntrega == TipoEntrega.Delivery),
            validos.Count(p => p.TipoEntrega == TipoEntrega.RecojoEnLocal),
            pizzaMasVendida is null ? null : Menu.Buscar(pizzaMasVendida.Codigo)?.Nombre);
    }
}
