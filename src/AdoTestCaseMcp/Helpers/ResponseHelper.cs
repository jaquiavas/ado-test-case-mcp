using System.Text.Json;

namespace AdoTestCaseMcp.Helpers;

public static class ResponseHelper
{
    private const int MaxResponseSize = 50 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public static string SerializeAndTruncate(object? value)
    {
        var json = JsonSerializer.Serialize(value, JsonOptions);
        if (json.Length <= MaxResponseSize)
            return json;

        return json[..MaxResponseSize] + "\n... [Response truncated at 50KB]";
    }
}
