using System.ComponentModel.DataAnnotations;

namespace Kontent.Ai.Delivery.Abstractions.Tests.Configuration;

public class RequiredIfAttributeTests
{
    private const string DefaultError = "Property Value is required when IsEnabled is True";

    [Theory]
    [InlineData(true, null, DefaultError)]
    [InlineData(true, "   ", DefaultError)]
    [InlineData(true, "value", null)]
    [InlineData(true, 42, null)]
    [InlineData(false, null, null)]
    public void ValueIsRequiredOnlyWhenTheConditionHolds(bool isEnabled, object? value, string? expectedError)
        => Assert.Equal(expectedError, Validate(new PropertyComparedModel { IsEnabled = isEnabled, Value = value }));

    [Fact]
    public void ComparedMemberCanBeAField()
        => Assert.Equal(DefaultError, Validate(new FieldComparedModel { IsEnabled = true }));

    [Fact]
    public void UnknownComparedMember_Throws()
        => Assert.Throws<NotSupportedException>(() => Validate(new MissingMemberModel()));

    [Fact]
    public void NullPropertyName_Throws()
        => Assert.Throws<ArgumentNullException>(() => new RequiredIfAttribute(null!, true));

    private static string? Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results.SingleOrDefault()?.ErrorMessage;
    }

    private sealed class PropertyComparedModel
    {
        public bool IsEnabled { get; init; }

        [RequiredIf(nameof(IsEnabled), true)]
        public object? Value { get; init; }
    }

    private sealed class FieldComparedModel
    {
        public bool IsEnabled;

        [RequiredIf(nameof(IsEnabled), true)]
        public string? Value { get; init; }
    }

    private sealed class MissingMemberModel
    {
        [RequiredIf("NonExistentMember", true)]
        public string? Value { get; init; }
    }
}
