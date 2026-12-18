using Moq;
using Pizzeria.Core.Autenticacion;

namespace Pizzeria.Tests.Autenticacion;

/// <summary>
/// Pruebas del login con Moq: el repositorio de usuarios es una dependencia externa (base de datos),
/// así que lo reemplazamos por un mock y verificamos (Verify) que el servicio lo use bien.
/// </summary>
public class ServicioAutenticacionTests
{
    private readonly Mock<IRepositorioUsuarios> _repositorio = new();
    private readonly HasherSha256 _hasher = new();
    private readonly ServicioAutenticacion _servicio;

    public ServicioAutenticacionTests()
    {
        _servicio = new ServicioAutenticacion(_repositorio.Object, _hasher);
    }

    private Usuario CrearUsuario(string nombre = "cliente", string contrasena = "Cliente123", int intentos = 0) =>
        new() { Id = 1, NombreUsuario = nombre, HashContrasena = _hasher.Hashear(contrasena), IntentosFallidos = intentos };

    [Fact]
    public void IniciarSesion_CredencialesCorrectas_IngresaYReiniciaIntentos()
    {
        // Arrange
        var usuario = CrearUsuario(intentos: 2);
        _repositorio.Setup(r => r.BuscarPorNombre("cliente")).Returns(usuario);

        // Act
        var resultado = _servicio.IniciarSesion("cliente", "Cliente123");

        // Assert
        Assert.True(resultado.Exito);
        Assert.Equal("Bienvenido, cliente", resultado.Mensaje);
        Assert.Equal(0, usuario.IntentosFallidos);
        _repositorio.Verify(r => r.Actualizar(usuario), Times.Once);
    }

    [Fact]
    public void IniciarSesion_UsuarioConMayusculasYEspacios_SeNormaliza()
    {
        _repositorio.Setup(r => r.BuscarPorNombre("cliente")).Returns(CrearUsuario());

        var resultado = _servicio.IniciarSesion("  CLIENTE ", "Cliente123");

        Assert.True(resultado.Exito);
    }

    [Theory]
    [InlineData(null, "Cliente123")]
    [InlineData("cliente", null)]
    [InlineData("   ", "Cliente123")]
    [InlineData("cliente", "")]
    public void IniciarSesion_CamposVacios_EsRechazadoSinConsultarRepositorio(string? usuario, string? contrasena)
    {
        var resultado = _servicio.IniciarSesion(usuario, contrasena);

        Assert.False(resultado.Exito);
        Assert.Equal("Usuario y contraseña son obligatorios", resultado.Mensaje);
        _repositorio.Verify(r => r.BuscarPorNombre(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void IniciarSesion_UsuarioNoExiste_MensajeGenerico()
    {
        _repositorio.Setup(r => r.BuscarPorNombre(It.IsAny<string>())).Returns((Usuario?)null);

        var resultado = _servicio.IniciarSesion("nadie", "Cliente123");

        Assert.False(resultado.Exito);
        Assert.Equal("Usuario o contraseña incorrectos", resultado.Mensaje);
    }

    [Fact]
    public void IniciarSesion_ContrasenaIncorrecta_SumaUnIntentoFallido()
    {
        var usuario = CrearUsuario();
        _repositorio.Setup(r => r.BuscarPorNombre("cliente")).Returns(usuario);

        var resultado = _servicio.IniciarSesion("cliente", "Equivocada1");

        Assert.False(resultado.Exito);
        Assert.Equal("Usuario o contraseña incorrectos", resultado.Mensaje);   // mismo mensaje que si el usuario no existiera (CWE-204)
        Assert.Equal(1, usuario.IntentosFallidos);
        _repositorio.Verify(r => r.Actualizar(usuario), Times.Once);
    }

    [Fact]
    public void IniciarSesion_TercerIntentoFallido_BloqueaLaCuenta()
    {
        // Límite: con 2 intentos previos, el tercero bloquea.
        var usuario = CrearUsuario(intentos: 2);
        _repositorio.Setup(r => r.BuscarPorNombre("cliente")).Returns(usuario);

        var resultado = _servicio.IniciarSesion("cliente", "Equivocada1");

        Assert.False(resultado.Exito);
        Assert.Equal("Cuenta bloqueada por demasiados intentos fallidos", resultado.Mensaje);
        Assert.True(usuario.Bloqueado);
    }

    [Fact]
    public void IniciarSesion_CuentaBloqueada_RechazaInclusoConContrasenaCorrecta()
    {
        var usuario = CrearUsuario(intentos: 3);
        _repositorio.Setup(r => r.BuscarPorNombre("cliente")).Returns(usuario);

        var resultado = _servicio.IniciarSesion("cliente", "Cliente123");

        Assert.False(resultado.Exito);
        Assert.Equal("Cuenta bloqueada por demasiados intentos fallidos", resultado.Mensaje);
        _repositorio.Verify(r => r.Actualizar(It.IsAny<Usuario>()), Times.Never);
    }

    [Fact]
    public void Registrar_DatosValidos_CreaClienteConContrasenaProtegida()
    {
        _repositorio.Setup(r => r.BuscarPorNombre("nuevo1")).Returns((Usuario?)null);

        var resultado = _servicio.Registrar("Nuevo1", "Segura123");

        Assert.True(resultado.Exito);
        _repositorio.Verify(r => r.Agregar(It.Is<Usuario>(u =>
            u.NombreUsuario == "nuevo1" &&
            u.Rol == Rol.Cliente &&
            u.HashContrasena != "Segura123")), Times.Once);
    }

    [Fact]
    public void Registrar_NombreUsuarioInvalido_EsRechazadoSinGuardar()
    {
        // Arrange: 3 caracteres, debajo del mínimo de 4
        var nombreCorto = "ana";

        // Act
        var resultado = _servicio.Registrar(nombreCorto, "Segura123");

        // Assert
        Assert.False(resultado.Exito);
        Assert.Equal("El nombre de usuario debe tener entre 4 y 15 caracteres", resultado.Mensaje);
        _repositorio.Verify(r => r.BuscarPorNombre(It.IsAny<string>()), Times.Never);
        _repositorio.Verify(r => r.Agregar(It.IsAny<Usuario>()), Times.Never);
    }

    [Fact]
    public void Registrar_ContrasenaInvalida_EsRechazadoSinGuardar()
    {
        // Arrange: contraseña sin mayúscula
        var contrasenaDebil = "segura123";

        // Act
        var resultado = _servicio.Registrar("nuevo1", contrasenaDebil);

        // Assert
        Assert.False(resultado.Exito);
        Assert.Equal("La contraseña debe tener al menos una mayúscula", resultado.Mensaje);
        _repositorio.Verify(r => r.Agregar(It.IsAny<Usuario>()), Times.Never);
    }

    // TDD ciclo 1 · Regla nueva: la contraseña no puede contener el nombre de usuario.
    [Theory]
    [InlineData("maria", "Maria2026")]      // mismo texto con otra mayúscula
    [InlineData("pedro", "Xpedro123A")]     // el usuario dentro de la contraseña
    public void Registrar_ContrasenaContieneElUsuario_EsRechazado(string nombre, string contrasena)
    {
        // Arrange
        _repositorio.Setup(r => r.BuscarPorNombre(nombre)).Returns((Usuario?)null);

        // Act
        var resultado = _servicio.Registrar(nombre, contrasena);

        // Assert
        Assert.False(resultado.Exito);
        Assert.Equal("La contraseña no puede contener el nombre de usuario", resultado.Mensaje);
        _repositorio.Verify(r => r.Agregar(It.IsAny<Usuario>()), Times.Never);
    }

    [Fact]
    public void Registrar_UsuarioYaExiste_EsRechazado()
    {
        _repositorio.Setup(r => r.BuscarPorNombre("cliente")).Returns(CrearUsuario());

        var resultado = _servicio.Registrar("cliente", "Segura123");

        Assert.False(resultado.Exito);
        Assert.Equal("El nombre de usuario ya está en uso", resultado.Mensaje);
        _repositorio.Verify(r => r.Agregar(It.IsAny<Usuario>()), Times.Never);
    }
}
