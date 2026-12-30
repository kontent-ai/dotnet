using System.Reflection;

namespace Kontent.Ai.Delivery.Abstractions.Tests.Configuration;

public class DeliveryOptionsCopyToTests
{
    [Fact]
    public void CopyTo_CopiesEveryPublicWritableProperty()
    {
        var writableProperties = typeof(DeliveryOptions)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p is { CanRead: true, CanWrite: true } && p.GetIndexParameters().Length == 0)
            .ToArray();

        Assert.NotEmpty(writableProperties);

        var defaults = new DeliveryOptions();
        var source = new DeliveryOptions();
        var values = writableProperties.ToDictionary(p => p, p => DistinctValueFor(p, p.GetValue(defaults)));
        foreach (var (property, value) in values)
        {
            property.SetValue(source, value);
        }

        var destination = new DeliveryOptions();
        source.CopyTo(destination);

        foreach (var (property, expected) in values)
        {
            var actual = property.GetValue(destination);
            Assert.True(
                Equals(expected, actual),
                $"DeliveryOptions.CopyTo did not copy '{property.Name}'. " +
                $"Expected '{expected}' but got '{actual}'. " +
                "Did you add a new property without updating CopyTo?");
        }
    }

    private static object DistinctValueFor(PropertyInfo property, object? defaultValue)
    {
        if (property.PropertyType == typeof(bool))
        {
            return !(bool)(defaultValue ?? false);
        }

        if (property.PropertyType == typeof(string))
        {
            return $"copyto-{property.Name}";
        }

        if (property.PropertyType == typeof(TimeSpan?))
        {
            return TimeSpan.FromMinutes(7);
        }

        throw new NotSupportedException(
            $"Add a distinct-value generator for '{property.Name}' of type '{property.PropertyType}' to this guard test.");
    }
}
