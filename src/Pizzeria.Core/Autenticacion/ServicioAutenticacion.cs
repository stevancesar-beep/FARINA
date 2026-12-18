namespace Pizzeria.Core.Autenticacion;

/// <summary>
/// MÓDULO 1 · AUTENTICACIÓN
/// Reglas de negocio:
///  - Usuario y contraseña son obligatorios.
///  - Tras 3 intentos fallidos seguidos la cuenta se bloquea.
///  - Un login correcto reinicia el contador de intentos.
///  - Nombre de usuario nuevo: de 4 a 15 caracteres, solo letras y números, que no exista.
///  - Contraseña nueva: de 8 a 20 caracteres, al menos 1 mayúscula y 1 número,
///    y no puede contener el nombre de usuario.
/// </summary>
public class ServicioAutenticacion
{
    public const int MaxIntentos = 3;

    /// <summary>
    /// Un solo mensaje para "el usuario no existe" y "la contraseña es incorrecta":
    /// si fueran distintos, un atacante podría averiguar qué usuarios existen (CWE-204).
    /// </summary>
    public const string MensajeCredencialesIncorrectas = "Usuario o contraseña incorrectos";
    public const int MinLargoContrasena = 8;
    public const int MaxLargoContrasena = 20;
    public const int MinLargoUsuario = 4;
    public const int MaxLargoUsuario = 15;

    private readonly IRepositorioUsuarios _repositorio;
    private readonly IHasherContrasenas _hasher;

    public ServicioAutenticacion(IRepositorioUsuarios repositorio, IHasherContrasenas hasher)
    {
        _repositorio = repositorio;
        _hasher = hasher;
    }

    public ResultadoLogin IniciarSesion(string? nombreUsuario, string? contrasena)
    {
        if (string.IsNullOrWhiteSpace(nombreUsuario) || string.IsNullOrWhiteSpace(contrasena))
        {
            return new ResultadoLogin(false, "Usuario y contraseña son obligatorios");
        }

        var usuario = _repositorio.BuscarPorNombre(Normalizar(nombreUsuario));
        if (usuario is null)
        {
            return new ResultadoLogin(false, MensajeCredencialesIncorrectas);
        }

        if (usuario.Bloqueado)
        {
            return new ResultadoLogin(false, "Cuenta bloqueada por demasiados intentos fallidos");
        }

        if (!_hasher.Verificar(contrasena, usuario.HashContrasena))
        {
            usuario.IntentosFallidos++;
            _repositorio.Actualizar(usuario);

            return usuario.Bloqueado
                ? new ResultadoLogin(false, "Cuenta bloqueada por demasiados intentos fallidos")
                : new ResultadoLogin(false, MensajeCredencialesIncorrectas);
        }

        usuario.IntentosFallidos = 0;
        _repositorio.Actualizar(usuario);
        return new ResultadoLogin(true, $"Bienvenido, {usuario.NombreUsuario}", usuario);
    }

    public ResultadoLogin Registrar(string? nombreUsuario, string? contrasena)
    {
        var validacionUsuario = ValidarNombreUsuario(nombreUsuario);
        if (!validacionUsuario.EsValida)
        {
            return new ResultadoLogin(false, validacionUsuario.Mensaje);
        }

        var nombre = Normalizar(nombreUsuario!);
        var validacionContrasena = ValidarContrasena(contrasena, nombre);
        if (!validacionContrasena.EsValida)
        {
            return new ResultadoLogin(false, validacionContrasena.Mensaje);
        }

        if (_repositorio.BuscarPorNombre(nombre) is not null)
        {
            return new ResultadoLogin(false, "El nombre de usuario ya está en uso");
        }

        var usuario = new Usuario
        {
            NombreUsuario = nombre,
            HashContrasena = _hasher.Hashear(contrasena!),
            Rol = Rol.Cliente
        };
        _repositorio.Agregar(usuario);
        return new ResultadoLogin(true, "Cuenta creada correctamente", usuario);
    }

    public static ResultadoValidacion ValidarNombreUsuario(string? nombreUsuario)
    {
        if (string.IsNullOrWhiteSpace(nombreUsuario))
        {
            return new ResultadoValidacion(false, "El nombre de usuario es obligatorio");
        }

        var nombre = nombreUsuario.Trim();
        if (nombre.Length < MinLargoUsuario || nombre.Length > MaxLargoUsuario)
        {
            return new ResultadoValidacion(false,
                $"El nombre de usuario debe tener entre {MinLargoUsuario} y {MaxLargoUsuario} caracteres");
        }

        if (!nombre.All(char.IsLetterOrDigit))
        {
            return new ResultadoValidacion(false, "El nombre de usuario solo puede tener letras y números");
        }

        return new ResultadoValidacion(true, "OK");
    }

    /// <param name="nombreUsuario">Opcional: si se indica, la contraseña no puede contenerlo.</param>
    public static ResultadoValidacion ValidarContrasena(string? contrasena, string? nombreUsuario = null)
    {
        if (string.IsNullOrEmpty(contrasena))
        {
            return new ResultadoValidacion(false, "La contraseña es obligatoria");
        }

        if (contrasena.Length < MinLargoContrasena || contrasena.Length > MaxLargoContrasena)
        {
            return new ResultadoValidacion(false,
                $"La contraseña debe tener entre {MinLargoContrasena} y {MaxLargoContrasena} caracteres");
        }

        if (!contrasena.Any(char.IsUpper))
        {
            return new ResultadoValidacion(false, "La contraseña debe tener al menos una mayúscula");
        }

        if (!contrasena.Any(char.IsDigit))
        {
            return new ResultadoValidacion(false, "La contraseña debe tener al menos un número");
        }

        if (!string.IsNullOrWhiteSpace(nombreUsuario) &&
            contrasena.Contains(nombreUsuario.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return new ResultadoValidacion(false, "La contraseña no puede contener el nombre de usuario");
        }

        return new ResultadoValidacion(true, "OK");
    }

    private static string Normalizar(string nombreUsuario) => nombreUsuario.Trim().ToLowerInvariant();
}
