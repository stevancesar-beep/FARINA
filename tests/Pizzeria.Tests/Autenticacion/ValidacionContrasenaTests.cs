using Pizzeria.Core.Autenticacion;

namespace Pizzeria.Tests.Autenticacion;

/// <summary>
/// Partición de equivalencia y valores límite de la contraseña.
/// Clases: vacía | menos de 8 (inválida) | 8 a 20 (válida) | más de 20 (inválida) | sin mayúscula | sin número.
/// Límites probados: 7, 8, 20 y 21 caracteres.
/// </summary>
public class ValidacionContrasenaTests
{
    [Theory]
    [InlineData("Abcdef1", false)]                 // 7 caracteres: justo debajo del límite
    [InlineData("Abcdef12", true)]                 // 8 caracteres: límite inferior
    [InlineData("Abcdefghijklmnopqr12", true)]     // 20 caracteres: límite superior
    [InlineData("Abcdefghijklmnopqrs12", false)]   // 21 caracteres: justo encima del límite
    public void ValidarContrasena_ValoresLimiteDeLargo(string contrasena, bool esperado)
    {
        // Act
        var resultado = ServicioAutenticacion.ValidarContrasena(contrasena);

        // Assert
        Assert.Equal(esperado, resultado.EsValida);
    }

    [Fact]
    public void ValidarContrasena_Vacia_EsInvalida()
    {
        var resultado = ServicioAutenticacion.ValidarContrasena("");

        Assert.False(resultado.EsValida);
        Assert.Equal("La contraseña es obligatoria", resultado.Mensaje);
    }

    [Fact]
    public void ValidarContrasena_SinMayuscula_EsInvalida()
    {
        var resultado = ServicioAutenticacion.ValidarContrasena("abcdef12");

        Assert.False(resultado.EsValida);
        Assert.Equal("La contraseña debe tener al menos una mayúscula", resultado.Mensaje);
    }

    [Fact]
    public void ValidarContrasena_SinNumero_EsInvalida()
    {
        var resultado = ServicioAutenticacion.ValidarContrasena("Abcdefgh");

        Assert.False(resultado.EsValida);
        Assert.Equal("La contraseña debe tener al menos un número", resultado.Mensaje);
    }
}
