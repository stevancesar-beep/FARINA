using Pizzeria.Core.Autenticacion;
using Pizzeria.Core.Pedidos;

namespace Pizzeria.Core.Infraestructura;

/// <summary>
/// Guarda usuarios en memoria (reemplaza a una base de datos en esta versión).
/// Usa lock porque la web atiende muchas peticiones a la vez y List no es segura entre hilos.
/// </summary>
public class RepositorioUsuariosEnMemoria : IRepositorioUsuarios
{
    private readonly List<Usuario> _usuarios = new();
    private readonly object _candado = new();
    private int _siguienteId = 1;

    public Usuario? BuscarPorNombre(string nombreUsuario)
    {
        lock (_candado)
        {
            return _usuarios.FirstOrDefault(u => u.NombreUsuario == nombreUsuario);
        }
    }

    public void Agregar(Usuario usuario)
    {
        lock (_candado)
        {
            usuario.Id = _siguienteId++;
            _usuarios.Add(usuario);
        }
    }

    public void Actualizar(Usuario usuario)
    {
        // En memoria el objeto ya está actualizado; con una base de datos aquí iría el UPDATE.
    }
}

/// <summary>Guarda pedidos en memoria (reemplaza a una base de datos en esta versión). Segura entre hilos.</summary>
public class RepositorioPedidosEnMemoria : IRepositorioPedidos
{
    private readonly List<Pedido> _pedidos = new();
    private readonly object _candado = new();
    private int _siguienteId = 1;

    public int Guardar(Pedido pedido)
    {
        lock (_candado)
        {
            pedido.Id = _siguienteId++;
            _pedidos.Add(pedido);
            return pedido.Id;
        }
    }

    public Pedido? Buscar(int pedidoId)
    {
        lock (_candado)
        {
            return _pedidos.FirstOrDefault(p => p.Id == pedidoId);
        }
    }

    public void Actualizar(Pedido pedido)
    {
    }

    public IReadOnlyList<Pedido> ListarPorCliente(int clienteId)
    {
        lock (_candado)
        {
            return _pedidos.Where(p => p.ClienteId == clienteId).ToList();
        }
    }

    public IReadOnlyList<Pedido> ListarPorFecha(DateOnly fecha)
    {
        lock (_candado)
        {
            return _pedidos.Where(p => DateOnly.FromDateTime(p.Fecha) == fecha).ToList();
        }
    }
}

public class RelojSistema : IReloj
{
    public DateTime Ahora => DateTime.Now;
}

/// <summary>Notificador de ejemplo: escribe en consola en vez de mandar un correo real.</summary>
public class NotificadorConsola : INotificador
{
    public bool NotificarPedidoConfirmado(int clienteId, int pedidoId, decimal total)
    {
        Console.WriteLine($"[Notificación] Cliente {clienteId}: tu pedido #{pedidoId} por S/ {total:0.00} fue confirmado.");
        return true;
    }
}
