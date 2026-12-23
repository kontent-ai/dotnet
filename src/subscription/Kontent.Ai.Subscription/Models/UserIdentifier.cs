using System.Runtime.CompilerServices;

namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// Identifies a user by id or by email.
/// </summary>
public sealed record UserIdentifier
{
    private UserIdentifier()
    {
    }

    /// <summary>The user's id. <c>null</c> when the user is identified by email.</summary>
    public string? Id { get; private init; }

    /// <summary>The user's email. <c>null</c> when the user is identified by id.</summary>
    public string? Email { get; private init; }

    /// <summary>
    /// Identifies a user by id.
    /// </summary>
    /// <param name="id">The user's id.</param>
    /// <exception cref="ArgumentException">The id is blank, contains <c>/</c>, or is <c>.</c> or <c>..</c>.</exception>
    public static UserIdentifier ById(string id) => new() { Id = PathSegment(id) };

    /// <summary>
    /// Identifies a user by email.
    /// </summary>
    /// <param name="email">The user's email.</param>
    /// <exception cref="ArgumentException">The email is blank, contains <c>/</c>, or is <c>.</c> or <c>..</c>. The API cannot look up an address with a slash.</exception>
    public static UserIdentifier ByEmail(string email) => new() { Email = PathSegment(email) };

    // Escaping does not help with these: "." and ".." would shorten the path and call a different endpoint, and the
    // API reads an escaped "/" as the literal text "%2F".
    private static string PathSegment(string value, [CallerArgumentExpression(nameof(value))] string? parameterName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);

        return value is "." or ".." || value.Contains('/')
            ? throw new ArgumentException($"'{value}' cannot be used to look up a user.", parameterName)
            : value;
    }
}
