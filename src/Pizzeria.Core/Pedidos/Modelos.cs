namespace Pizzeria.Core.Pedidos;

public enum Tamano
{
    Personal,
    Mediana,
    Familiar
}

public enum TipoEntrega
{
    RecojoEnLocal,
    Delivery
}

public enum EstadoPedido
{
    Registrado,
    Cancelado
}

public record Pizza(string Codigo, string Nombre, decimal PrecioPersonal, decimal PrecioMediana, decimal PrecioFamiliar)
{
    public decimal Precio(Tamano tamano) => tamano switch
    {
        Tamano.Personal => PrecioPersonal,
        Tamano.Mediana => PrecioMediana,
        _ => PrecioFamiliar
    };
}

public record LineaPedido(string CodigoPizza, Tamano Tamano, int Cantidad);

public class Pedido
{
    public int Id { get; set; }
    public int ClienteId { get; init; }
    public List<LineaPedido> Lineas { get; init; } = new();
    public TipoEntrega TipoEntrega { get; init; }
    public string? Direccion { get; init; }
    public decimal Subtotal { get; init; }
    public decimal CostoDelivery { get; init; }
    public decimal Total => Subtotal + CostoDelivery;
    public DateTime Fecha { get; init; }
    public EstadoPedido Estado { get; set; } = EstadoPedido.Registrado;
    public int CantidadPizzas => Lineas.Sum(l => l.Cantidad);
}

public record ResultadoPedido(bool Exito, string Mensaje, Pedido? Pedido = null);

public record ResumenDelDia(
    DateOnly Fecha,
    int CantidadPedidos,
    int PedidosCancelados,
    decimal TotalVendido,
    int PedidosDelivery,
    int PedidosLocal,
    string? PizzaMasVendida);
