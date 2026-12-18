namespace Pizzeria.Core.Autenticacion;

/// <summary>Dependencia externa: donde se guardan los usuarios (base de datos, memoria, etc.).</summary>
public interface IRepositorioUsuarios
{
    Usuario? BuscarPorNombre(string nombreUsuario);
    void Agregar(Usuario usuario);
    void Actualizar(Usuario usuario);
}

/// <summary>Dependencia externa: cómo se protegen las contraseñas.</summary>
public interface IHasherContrasenas
{
    string Hashear(string contrasena);
    bool Verificar(string contrasena, string hash);
}
