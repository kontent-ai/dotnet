using Kontent.Ai.Management.Tests.Base;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Kontent.Ai.Management.Tests.ApiApproval;

/// <summary>
/// Pins the JSON names, enum values and fixed values (<c>op</c>, <c>type</c>) of the models. The endpoint tests read
/// and write through the same attributes, so a wrong name looks right to them.
/// </summary>
public class WireContractApprovalTests
{
    private const string RootNamespace = "Kontent.Ai.Management.";

    [Fact]
    public Task ManagementWireContract_ShouldNotChangeUnexpectedly()
        => Verifier.Verify(string.Join('\n', typeof(ManagementClient).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && !type.IsGenericTypeDefinition && HasJsonNames(type))
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .Select(type => $"{type.FullName![RootNamespace.Length..]}: {string.Join(", ", type.IsEnum ? EnumValues(type) : Properties(type))}")));

    private static bool HasJsonNames(Type type)
        => type.GetMembers().Any(member => member.IsDefined(typeof(JsonPropertyNameAttribute), inherit: true)
            || member.IsDefined(typeof(JsonStringEnumMemberNameAttribute), inherit: false));

    private static IEnumerable<string> EnumValues(Type type)
        => Enum.GetValues(type).Cast<object>().Select(value => $"{value} = {Serialize(value)}");

    // A property under [JsonIgnore] stays in the metadata, but without accessors.
    private static IEnumerable<string> Properties(Type type)
        => SharedTestJsonOptions.Default.GetTypeInfo(type).Properties
            .Where(property => property.Get is not null || property.Set is not null)
            .OrderBy(property => property.Name, StringComparer.Ordinal)
            .Select(property => property.Set is null ? $"{property.Name} = {FixedValue(type, property)}" : property.Name);

    private static string FixedValue(Type type, JsonPropertyInfo property)
        => Serialize(property.Get!(RuntimeHelpers.GetUninitializedObject(type)));

    private static string Serialize(object? value) => JsonSerializer.Serialize(value, SharedTestJsonOptions.Default);
}
