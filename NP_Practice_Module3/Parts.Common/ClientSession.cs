using System.Collections.Generic;

namespace Parts.Common;

public sealed class ClientSession
{
    public string Key { get; init; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Endpoint { get; init; } = string.Empty;
    public DateTime ConnectedAtUtc { get; init; } = DateTime.UtcNow;
    public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
    public Queue<DateTime> RequestTimes { get; } = new();
}
