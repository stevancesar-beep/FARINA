using System.Security.Cryptography;
using System.Text;

namespace Pizzeria.Core.Autenticacion;

/// <summary>
/// Hash SHA-256 con sal aleatoria. Formato guardado: "sal:hash" (ambos en Base64).
/// </summary>
public class HasherSha256 : IHasherContrasenas
{
    public string Hashear(string contrasena)
    {
        var sal = RandomNumberGenerator.GetBytes(16);
        return $"{Convert.ToBase64String(sal)}:{Calcular(sal, contrasena)}";
    }

    public bool Verificar(string contrasena, string hash)
    {
        var partes = hash.Split(':');
        if (partes.Length != 2)
        {
            return false;
        }

        var sal = Convert.FromBase64String(partes[0]);
        return Calcular(sal, contrasena) == partes[1];
    }

    private static string Calcular(byte[] sal, string contrasena)
    {
        var datos = sal.Concat(Encoding.UTF8.GetBytes(contrasena)).ToArray();
        return Convert.ToBase64String(SHA256.HashData(datos));
    }
}
