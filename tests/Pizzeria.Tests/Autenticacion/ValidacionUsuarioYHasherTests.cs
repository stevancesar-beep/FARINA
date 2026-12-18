using Pizzeria.Core.Autenticacion;
using Pizzeria.Core.Infraestructura;

namespace Pizzeria.Tests.Autenticacion;

public class ValidacionUsuarioYHasherTests
{
    // Valores límite del nombre de usuario (válido de 4 a 15 caracteres).
    [Theory]
    [InlineData("abc", false)]
    [InlineData("abcd", true)]
    [InlineData("abcdefghijklmno", true)]
    [InlineData("abcdefghijklmnop", false)]
    [InlineData("juan perez", false)]   // espacio: carácter no permitido
    [InlineData("", false)]
    public void ValidarNombreUsuario_Limites(string nombre, bool esperado)
    {
        Assert.Equal(esperado, ServicioAutenticacion.ValidarNombreUsuario(nombre).EsValida);
    }

    [Fact]
    public void Hasher_NoGuardaLaContrasenaEnTextoPlanoYLaVerifica()
    {
        var hasher = new HasherSha256();

        var hash = hasher.Hashear("Cliente123");

        Assert.DoesNotContain("Cliente123", hash);
        Assert.True(hasher.Verificar("Cliente123", hash));
        Assert.False(hasher.Verificar("cliente123", hash));
    }

    [Fact]
    public void Hasher_MismaContrasena_GeneraHashesDistintosPorLaSal()
    {
        var hasher = new HasherSha256();

        Assert.NotEqual(hasher.Hashear("Cliente123"), hasher.Hashear("Cliente123"));
    }

    [Fact]
    public void Flujo_RegistroYLoginConRepositorioEnMemoria()
    {
        // Prueba de integración entre el servicio y el fake en memoria.
        var servicio = new ServicioAutenticacion(new RepositorioUsuariosEnMemoria(), new HasherSha256());

        var registro = servicio.Registrar("maria", "Pizza2026");
        var login = servicio.IniciarSesion("maria", "Pizza2026");

        Assert.True(registro.Exito);
        Assert.True(login.Exito);
        Assert.Equal(1, login.Usuario!.Id);
    }
}
