namespace Parts.Common;

public static class PartCatalog
{
    private static readonly Dictionary<string, decimal> Prices = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CPU"] = 25990m,
        ["GPU"] = 78990m,
        ["RAM"] = 4990m,
        ["SSD"] = 6990m,
        ["HDD"] = 3490m,
        ["Motherboard"] = 8990m,
        ["PSU"] = 5490m,
        ["Case"] = 3990m,
        ["Cooler"] = 2490m,
        ["CPUFan"] = 1490m,
        ["Fan"] = 890m,
        ["Cable"] = 490m,
        ["Monitor"] = 19990m,
        ["Keyboard"] = 1990m,
        ["Mouse"] = 990m
    };

    public static bool TryGetPrice(string part, out decimal price) =>
        Prices.TryGetValue((part ?? string.Empty).Trim(), out price);

    public static IReadOnlyDictionary<string, decimal> All => Prices;
}
