namespace Pizzeria.Core.Autenticacion;

public enum Rol
{
    Cliente,
    Administrador
}

public class Usuario
{
    public int Id { get; set; }
    public string NombreUsuario { get; init; } = "";
    public string HashContrasena { get; set; } = "";
    public Rol Rol { get; init; } = Rol.Cliente;
    public int IntentosFallidos { get; set; }

    public bool Bloqueado => IntentosFallidos >= ServicioAutenticacion.MaxIntentos;
}

public record ResultadoLogin(bool Exito, string Mensaje, Usuario? Usuario = null);

public record ResultadoValidacion(bool EsValida, string Mensaje);
