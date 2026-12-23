# Kontent.ai Subscription SDK for .NET

Official .NET SDK for the [Kontent.ai Subscription API](https://kontent.ai/learn/docs/apis/subscription-api).

## Installation

```sh
dotnet add package Kontent.Ai.Subscription
```

The SDK targets `net10.0`. See the [changelog](https://github.com/kontent-ai/dotnet/blob/main/src/subscription/CHANGELOG.md) for what each release changed.

## Quick start

You need your subscription's id and a [Subscription API key](https://kontent.ai/learn/docs/apis/subscription-api/api-keys),
which is not the Management API key.

```csharp
using Kontent.Ai.Subscription;

services.AddSubscriptionClient(subscription => subscription.Options.Configure(options =>
{
    options.SubscriptionId = "your-subscription-id";
    options.ApiKey = "your-subscription-api-key";
}));
```

Inject `ISubscriptionClient` and call it. A failed call returns a failed result instead of throwing:

```csharp
var result = await client.ListDatacentersAsync();

if (result.IsSuccess)
{
    foreach (var datacenter in result.Value)
    {
        Console.WriteLine($"{datacenter.Id}: {datacenter.Name}");
    }
}
else
{
    Console.WriteLine($"{result.StatusCode}: {result.Error.Message}");
}
```

Without a container, build the client with `SubscriptionClient.Create(...)`, which takes the same configuration. Keep it
for the lifetime of your application and dispose it at the end.

## License

Distributed under the MIT License. See [LICENSE](https://github.com/kontent-ai/dotnet/blob/main/LICENSE.md).
