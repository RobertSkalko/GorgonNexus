using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GorgonNexus.Core.Models;

public sealed class LenientInt32Converter : JsonConverter<int>
{
    public override int Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                if (reader.TryGetInt32(out var number))
                {
                    return number;
                }

                if (reader.TryGetDouble(out var floating))
                {
                    return (int)floating;
                }

                return 0;
            case JsonTokenType.String:
                var text = reader.GetString();
                return int.TryParse(
                    text,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out var parsed)
                    ? parsed
                    : 0;
            case JsonTokenType.StartArray:
            case JsonTokenType.StartObject:
                reader.Skip();
                return 0;
            case JsonTokenType.Null:
                return 0;
            default:
                reader.Skip();
                return 0;
        }
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value);
}
