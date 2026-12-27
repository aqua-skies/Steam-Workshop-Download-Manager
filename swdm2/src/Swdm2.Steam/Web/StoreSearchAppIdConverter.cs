using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Swdm2.Steam.Web;

// Steam returns numeric AppIds; historical fixtures used strings, including empty missing IDs.
internal sealed class StoreSearchAppIdConverter : JsonConverter<int?>
{
    public StoreSearchAppIdConverter() { }

    public override int? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var number)) return number;
        if (reader.TokenType == JsonTokenType.String)
        {
            var text = reader.GetString();
            if (string.IsNullOrEmpty(text)) return null;
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)) return parsed;
        }
        throw new JsonException("Store search AppId must be an integer or numeric string.");
    }

    public override void Write(Utf8JsonWriter writer, int? value, JsonSerializerOptions options)
    {
        if (value.HasValue) writer.WriteNumberValue(value.Value);
        else writer.WriteNullValue();
    }
}
