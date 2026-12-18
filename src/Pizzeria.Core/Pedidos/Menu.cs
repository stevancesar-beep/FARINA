namespace Pizzeria.Core.Pedidos;

/// <summary>Carta de la pizzería (precios en soles).</summary>
public static class Menu
{
    public static readonly IReadOnlyList<Pizza> Pizzas = new List<Pizza>
    {
        new("AME", "Americana", 15m, 28m, 40m),
        new("HAW", "Hawaiana", 17m, 31m, 44m),
        new("PEP", "Pepperoni", 18m, 32m, 46m),
        new("VEG", "Vegetariana", 16m, 30m, 42m),
        new("CHI", "Chiclayana", 20m, 36m, 52m)
    };

    public static Pizza? Buscar(string? codigo) =>
        Pizzas.FirstOrDefault(p => string.Equals(p.Codigo, codigo?.Trim(), StringComparison.OrdinalIgnoreCase));
}
