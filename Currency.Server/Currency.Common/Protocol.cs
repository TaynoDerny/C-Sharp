using System.Text.Json;

namespace Currency.Common;

public static class Protocol
{
    public static string Serialize<T>(T obj) => JsonSerializer.Serialize(obj);
    public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json);
}