using System.Text.Json;
using System.Text.Json.Serialization;

namespace GorgonNexus.Core.Models;

public sealed class SingleOrArrayConverter<T> : JsonConverter<List<T>>
{
    public override List<T> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return new List<T>();
        }

        if (reader.TokenType == JsonTokenType.StartObject)
        {
            var item = JsonSerializer.Deserialize<T>(ref reader, options);
            return item is null ? new List<T>() : new List<T> { item };
        }

        if (reader.TokenType == JsonTokenType.StartArray)
        {
            var items = new List<T>();
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndArray)
                {
                    break;
                }

                if (reader.TokenType == JsonTokenType.StartObject)
                {
                    var item = JsonSerializer.Deserialize<T>(ref reader, options);
                    if (item is not null)
                    {
                        items.Add(item);
                    }
                }
                else
                {
                    reader.Skip();
                }
            }

            return items;
        }

        reader.Skip();
        return new List<T>();
    }

    public override void Write(
        Utf8JsonWriter writer,
        List<T> value,
        JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var item in value)
        {
            JsonSerializer.Serialize(writer, item, options);
        }

        writer.WriteEndArray();
    }
}
