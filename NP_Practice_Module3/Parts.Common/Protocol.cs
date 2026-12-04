namespace Parts.Common;

public static class Protocol
{
    public const string Sep = "|";

    public const string CmdHello = "HELLO";
    public const string CmdPrice = "PRICE";
    public const string CmdParts = "PARTS";
    public const string CmdBye = "BYE";

    public const string MsgWelcome = "WELCOME";
    public const string MsgPrice = "PRICE";
    public const string MsgUnknown = "UNKNOWN";
    public const string MsgParts = "PARTS";
    public const string MsgReject = "REJECT";
    public const string MsgBye = "BYE";
    public const string MsgError = "ERROR";

    public static string Hello(string name) => CmdHello + Sep + name;
    public static string Price(string part) => CmdPrice + Sep + part;

    public static string[] Split(string message) =>
        (message ?? string.Empty).Trim().Split(Sep, StringSplitOptions.None);
}
