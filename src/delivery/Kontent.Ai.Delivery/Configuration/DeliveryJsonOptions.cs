using System.Text.Json;

namespace Kontent.Ai.Delivery.Configuration;

/// <summary>
/// Holds the <see cref="JsonSerializerOptions"/> the SDK reads the wire with, under a service type only
/// this assembly names.
/// </summary>
/// <remarks>
/// <see cref="JsonSerializerOptions"/> itself is a service type that belongs to the application, and
/// registering an instance of it is ordinary. Sharing that type with the SDK would let an application's own
/// options replace the SDK's and its converters. A private type keeps the two apart.
/// </remarks>
internal sealed class DeliveryJsonOptions(JsonSerializerOptions value)
{
    public JsonSerializerOptions Value { get; } = value;
}
