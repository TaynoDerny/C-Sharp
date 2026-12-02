namespace Quotes.Core;

public sealed class ServerOptions
{
    public int Port { get; init; } = QuoteProtocol.DefaultPort;
    public int MaxClients { get; init; } = QuoteProtocol.DefaultMaxClients;
    public int MaxQuotesPerUser { get; init; } = QuoteProtocol.DefaultMaxQuotesPerUser;
    public IReadOnlyDictionary<string, string> Users { get; init; } = DefaultUsers;

    public static IReadOnlyDictionary<string, string> DefaultUsers { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["alice"] = "1234",
            ["bob"] = "2345",
            ["admin"] = "admin"
        };
}
