namespace Kontent.Ai.Subscription;

/// <summary>
/// Resolves <see cref="ISubscriptionClient"/> instances registered with <c>AddSubscriptionClient</c>.
/// </summary>
public interface ISubscriptionClientFactory
{
    /// <summary>
    /// Returns the default client.
    /// </summary>
    /// <exception cref="InvalidOperationException">No default client is registered.</exception>
    ISubscriptionClient Get();

    /// <summary>
    /// Returns the client registered under <paramref name="name"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">No client with that name is registered.</exception>
    ISubscriptionClient Get(string name);
}
