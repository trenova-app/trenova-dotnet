using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trenova.Sdk;

// A missing value leaves a PATCH field unchanged. An explicit null clears it.
public readonly record struct Optional<T>
{
    public T? Value { get; }
    public bool IsSet { get; }
    public Optional(T value) => (Value, IsSet) = (value, true);
    public static implicit operator Optional<T>(T value) => new(value);
}

public sealed class OptionalConverter<T> : JsonConverter<Optional<T>>
{
    public override Optional<T> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        => new(JsonSerializer.Deserialize<T>(ref reader, options)!);
    public override void Write(Utf8JsonWriter writer, Optional<T> value, JsonSerializerOptions options)
        => JsonSerializer.Serialize(writer, value.Value, options);
}
