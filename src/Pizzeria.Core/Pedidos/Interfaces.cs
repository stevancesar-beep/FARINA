namespace Pizzeria.Core.Pedidos;

/// <summary>Dependencia externa: donde se guardan los pedidos.</summary>
public interface IRepositorioPedidos
{
    int Guardar(Pedido pedido);
    Pedido? Buscar(int pedidoId);
    void Actualizar(Pedido pedido);
    IReadOnlyList<Pedido> ListarPorCliente(int clienteId);
    IReadOnlyList<Pedido> ListarPorFecha(DateOnly fecha);
}

/// <summary>Dependencia externa: aviso al cliente (correo, WhatsApp, etc.).</summary>
public interface INotificador
{
    bool NotificarPedidoConfirmado(int clienteId, int pedidoId, decimal total);
}

/// <summary>Dependencia externa: la hora actual (se reemplaza en las pruebas).</summary>
public interface IReloj
{
    DateTime Ahora { get; }
}
