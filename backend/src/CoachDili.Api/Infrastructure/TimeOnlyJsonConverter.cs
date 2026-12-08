using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CoachDili.Api.Infrastructure;

/// <summary>Reads and writes <see cref="TimeOnly"/> as <c>HH:mm</c> (docs/api.md §1); seconds are rejected.</summary>
internal sealed class TimeOnlyJsonConverter : JsonConverter<TimeOnly>
{
    private const string _format = "HH:mm";

    public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String
            && TimeOnly.TryParseExact(reader.GetString(), _format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
                ? time
                : throw new JsonException($"Expected a time in the format {_format}.");

    /// <summary>Describes <see cref="TimeOnly"/> in OpenAPI as the <c>HH:mm</c> string this converter uses.</summary>
    public static Task TransformSchemaAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.JsonTypeInfo.Type == typeof(TimeOnly))
        {
            schema.Type = JsonSchemaType.String;
            schema.Format = null;
            schema.Pattern = "^([01][0-9]|2[0-3]):[0-5][0-9]$";
        }

        return Task.CompletedTask;
    }

    public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString(_format, CultureInfo.InvariantCulture));
}
