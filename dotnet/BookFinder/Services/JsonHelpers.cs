using System.Text.RegularExpressions;
using System.Text.Json;

namespace BookFinder.Services;

/// <summary>Acceso tolerante a campos de JSON con formas distintas (string/lista/número).</summary>
public static class JsonHelpers
{
    public static string? Str(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public static string? Scalar(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
            ? ScalarValue(value)
            : null;

    public static IEnumerable<string> Strings(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
            yield break;

        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                var text = ScalarValue(item);
                if (!string.IsNullOrWhiteSpace(text))
                    yield return text!;
            }
        }
        else
        {
            var text = ScalarValue(value);
            if (!string.IsNullOrWhiteSpace(text))
                yield return text!;
        }
    }

    public static string? First(JsonElement element, string name) =>
        Strings(element, name).FirstOrDefault();

    public static string? Year(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var match = Regex.Match(text, @"(?:1[5-9]\d{2}|20\d{2}|21\d{2})");
        return match.Success ? match.Value : null;
    }

    private static string? ScalarValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => null,
    };
}
