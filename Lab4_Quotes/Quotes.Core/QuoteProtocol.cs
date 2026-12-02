namespace Quotes.Core;

public static class QuoteProtocol
{
    public const int DefaultPort = 5050;
    public const int DefaultMaxClients = 3;
    public const int DefaultMaxQuotesPerUser = 5;

    public const string AuthCommand = "AUTH";
    public const string GetCommand = "GET";
    public const string QuitCommand = "QUIT";

    public const string AuthOkPrefix = "AUTH_OK";
    public const string AuthFailPrefix = "AUTH_FAIL";
    public const string QuotePrefix = "QUOTE";
    public const string LimitPrefix = "LIMIT";
    public const string BusyPrefix = "BUSY";
    public const string ByePrefix = "BYE";
    public const string ErrorPrefix = "ERROR";

    public static string Auth(string login, string password) => $"{AuthCommand} {login} {password}";
    public static string AuthOk(string login) => $"{AuthOkPrefix} {login}";
    public static string AuthFail(string message) => $"{AuthFailPrefix} {message}";
    public static string Quote(string text) => $"{QuotePrefix} {text}";
    public static string Limit(string message) => $"{LimitPrefix} {message}";
    public static string Busy(string message) => $"{BusyPrefix} {message}";
    public static string Bye(string message) => $"{ByePrefix} {message}";
    public static string Error(string message) => $"{ErrorPrefix} {message}";

    public static (string Head, string Body) Parse(string line)
    {
        int index = line.IndexOf(' ');

        if (index < 0)
            return (line.Trim(), string.Empty);

        return (line[..index], line[(index + 1)..].Trim());
    }
}
