# For developers: how the Delivery SDK is put together

This is the map for someone changing the SDK, not using it. It names the boundaries, says what each
one guarantees, and points at the file where the guarantee lives. Consumer-facing behaviour is in the
[README](../README.md); caching in depth is in the [caching guide](caching-guide.md); rich text
rendering in the [rich text guide](rich-text-customization.md).

Unless a package or repository path is given, paths below are relative to `src/delivery/Kontent.Ai.Delivery/`.
`Abstractions/` refers to the sibling `Kontent.Ai.Delivery.Abstractions/` project. Shared code lives under
`src/common/` and is compiled into this assembly; see [that README](../../common/README.md) for why
it is source rather than a package.

## The shape of a request

```text
IDeliveryClient.GetItem<T>(codename)            DeliveryClient.cs
  -> ItemQuery<T>                               Api/QueryBuilders/ItemQuery.cs
     -> cache lookup (if a manager is attached)  Api/QueryBuilders/Helpers/QueryExecutor.cs
        miss -> IDeliveryApi (Refit)             Api/IDeliveryApi.*.cs
                -> handler chain                 Handlers/, src/common/Http/
                -> converters keep the raw JSON  Serialization/Converters/
             -> hydrate elements onto the model  ContentItems/Mapping/
             -> dependency keys from that JSON   ContentItems/Processing/ResponseDependencyExtractor.cs
             -> store (hydrated or raw)          Kontent.Ai.Delivery.Caching
  -> IDeliveryResult<T>                          Abstractions/SharedModels/DeliveryResult.cs
```

Every layer is internal except the two ends: `IDeliveryClient` and the query interfaces at the top,
`IDeliveryResult<T>` and the models at the bottom. The public API is gated per package by an approval
snapshot in each package's test project under `ApiApproval`; a change to it fails the approval test until the
`.received.txt` is reviewed and accepted.

## Registration

`AddDeliveryClient` and `DeliveryClient.Create` run the same registration
(`Extensions/ServiceCollectionExtensions.cs`). A client is a *name*: its options, HTTP client, Refit
client, cache manager and the client itself are keyed services under that name, and the default
client's are also registered unkeyed so an application that asks for `IDeliveryClient` or
`IDeliveryCacheManager` gets it without knowing the key. The sequence - duplicate check, validated
options, one Refit client per transport with its resilience and handlers, then the client and its
factory - is `src/common/Clients/ClientRegistration.cs`, shared with the Management and Sync SDKs.

`DeliveryClient.Create` runs it over a private container the client owns. That is why a standalone
client behaves like a container-resolved one: same handler chain, same connection recycling, same
options copy.

The SDK's own dependencies (`ServiceCollectionExtensions.Dependencies.cs`) are `TryAdd`ed once and
shared by every client: the JSON options under a private wrapper type (`Configuration/DeliveryJsonOptions.cs`,
so an application registering `JsonSerializerOptions` for itself cannot replace the SDK's), the type
provider, the deserializer, the element mapper and the item mapper.

## Transport

`IDeliveryApi` is a Refit interface split by endpoint family (`Api/IDeliveryApi.Items.cs` and
siblings), source-generated, one method per endpoint returning `IApiResponse<T>`. The handler chain
around it, outermost first:

1. **Resilience** - `src/common/Http/DefaultResilience.cs`: retry on the shared predicate
   (`HttpRetryPredicates.cs`), `Retry-After` honoured (`HttpRetryDelay.cs`), a per-attempt timeout and a
   total timeout from `DeliveryOptions.Timeout` (`HttpClientTimeouts.cs`). Retry options are tuned by
   `TuneRetry` before assembly; the pipeline is replaced wholesale by
   `ConfigureResilience` on the builder.
2. **Tracking** - `Handlers/TrackingHandler.cs`: `X-KC-SDKID`, and `X-KC-SOURCE` from the calling
   assembly's `DeliverySourceTrackingHeader` attribute.
3. **Authentication and endpoint** - `Handlers/DeliveryAuthenticationHandler.cs`: the configured endpoint,
   the environment id in the path, and the API key for the preview or secure endpoint, set anew for every
   attempt from the URI Refit built. Only requests Refit marks as `IDeliveryApi`'s get them; a request the
   application sends through the same HTTP client leaves without `Authorization`.

Filters reach the URL through a Refit query converter (`Api/Filtering/FilterQueryConverter.cs`), after the
other query parameters. They are an ordered list rather than a dictionary, because the same key can
appear more than once.

An `IApiResponse<T>` becomes an `IDeliveryResult<T>` in `Extensions/RefitApiResponseExtensions.cs`:
status, headers, `X-Stale-Content`, and an `IError` parsed from the body by
`src/common/Http/RefitErrorParsing.cs`, with the exception on `Error.Exception` when the failure was
a transport one.

## Queries

One class per endpoint under `Api/QueryBuilders/`. A query holds its parameters as an immutable
params record (`Api/QueryParams/`) plus the ordered filter list, and captures both, with the
wait and expiration settings, when `ExecuteAsync` starts. The cache key and the API request must come
from that one capture: a cache manager may run the factory later, and a builder changed in between
would store one query's response under another query's key.

`Helpers/QueryExecutor.cs` runs the query: it logs it and, for item, items, type, types, taxonomy and
taxonomies, reads it through the cache. The builder supplies the key, the API call and the dependency
keys.

- The factory throws `OriginUnavailableException` for an outage, so a fail-safe manager may serve a
  stale copy, and returns `null` for any other failure, which drops the stale copy too.
- Where the value came from is read from the manager's `FromFactory` and `IsStale`, never from
  whether the factory ran: an eager refresh runs it in the background of a cache hit.
- Item queries store the hydrated value or a raw payload (`Caching/CachedRawItemsPayload.cs`),
  depending on the manager's `StorageMode`. A raw payload is stored before hydration, so a model that
  cannot be filled does not cost other models the entry. The first hit rehydrates it, and the payload
  instance keeps that value for later hits, never serialized, under a `RestoreKey`: the model type and
  everything of the client that shapes the value. Anything new that shapes it belongs in that key. A miss
  returns the value the factory already hydrated.
- Hydration runs through `DeliveryResult.Hydrate`, which turns what it throws into a failed result
  with the response's status, the same as for a body that cannot be deserialized. That status is not an
  outage, so no stale copy is served for it. Cancellation still throws.

A listing page with a successor carries a fetcher that runs the same captured request with a new
`Skip`. It is attached after the cache lookup, so it is never stored.

Languages, single elements and used-in never touch the cache. Feed enumeration
(`EnumerateItemsQuery.cs`, `Abstractions/SharedModels/DeliveryEnumeration.cs`) is a walk over
continuation tokens that captures its request when it starts, so every page sends the same query; a
failed page throws `DeliveryRequestException`, because a walk has no single result to carry a failure in.

The runtime-typed queries (`DynamicItemQuery.cs`, `DynamicItemsQuery.cs`) wrap the typed ones over
`IDynamicElements`, then ask the mapper to re-read each item as whatever type the type provider names
for its content type. That conversion is passed into the typed query and runs inside its logging, so a
conversion that fails is the one outcome the query logs. They are not cached: the result type varies
per item.

## Results

`IDeliveryResult<T>` (`Abstractions/SharedModels/`) is the one return shape: `Value`, `IsSuccess`,
`Error`, `StatusCode`, `HasStaleContent`, `ResponseHeaders`, `RequestUrl`, and two things the cache
adds - `ResponseSource` (`Origin`, `Cdn`, `Cache`, `FailSafe`) and `DependencyKeys`. Successful item,
type and taxonomy queries expose dependency keys even without a cache manager, for downstream output
caching. Languages, element definitions and used-in results do not provide dependency keys.

## Deserialization and hydration

The converters (`Serialization/Converters/`) do two things at once: build the `ContentItem<T>` shell
with `System` and its `Elements` (an empty model, or raw JSON per element in dynamic mode), and keep the
item's raw JSON on it (`IRawContentItem`).
Everything after deserialization reads that JSON rather than the model:

- **Dependency keys** are read from the raw item, every `modular_content` entry and the elements of
  both (`ContentItems/Processing/ResponseDependencyExtractor.cs`), by the element's `type`
  discriminator. No model is consulted, so two models reading the same item carry the same keys and a
  raw-JSON cache entry can be shared between them. Asset elements yield no key; the caching guide's
  "Asset events" section says why and what to do instead.
- **Hydration** (`ContentItems/Mapping/ContentItemMapper.cs`) fills every mapped property of
  the empty model - simple values, rich text, assets, taxonomy, linked items, date-time - through compiled
  setters cached per model type (`PropertyMappingInfo.cs`). A value-type model is refused there, since
  a setter on a boxed copy would lose everything.
- **Linked items** (`LinkedItemResolver.cs`) are deserialized from `modular_content` on demand, to the
  type the provider names, and mapped by the same mapper. One `MappingContext` maps a whole response:
  every root is registered in `MappingContext.Items` and queued, then the queue is drained. A link
  resolves to the registered instance, or deserializes the item, registers it and queues it. The
  invariant is *allocate, register, then populate*: a codename is one instance per response, a cycle
  closes on it, also through a root, and a chain of links does not grow the stack. A link is resolved
  only when `modular_content` carries the item, so a listing without depth does not link its roots to
  each other.

`ContentItems/TypeProvider.cs` is the default `ITypeProvider`: it combines the source-generated
`GeneratedTypeProvider` of the entry assembly and of each assembly it references, in that order, and
answers null for everything when there is none, which keeps items dynamic. An application that registers its own
`ITypeProvider` replaces it. `ItemTypingStrategy.cs` turns the provider's answer into a decision per
item, with `IDynamicElements` meaning "keep the envelope".

## Rich text

`ContentItems/Processing/RichTextParser.cs` parses the element's HTML with AngleSharp once and turns
it into an SDK-owned block tree (`ContentItems/RichText/Blocks/`): HTML nodes with children, text,
inline images, content item links, and embedded content, which is a linked item or component resolved
through the same `LinkedItemResolver`. The public model exposes the tree, never AngleSharp.

Rendering is `ContentItems/RichText/Resolution/HtmlResolver.cs` over the options assembled by
`HtmlResolverBuilder.cs`. A resolver can be reused concurrently; `ToHtmlAsync` creates one when none is supplied.
Each render is a `RenderPass` that
owns the cancellation token and the child-resolver delegate, so concurrent renders do not interfere
and cancellation is checked before every block at every depth. Dispatch order per block: a type-based
resolver for embedded content, then a codename-based one, then a missing-resolver comment or
exception; for HTML nodes, the conditional resolvers in registration order, then the default.

## Caching

The contract is `Abstractions/Caching/IDeliveryCacheManager.cs`: `GetOrSetAsync` with a factory that
returns the value plus its dependency keys, `InvalidateAsync` over those keys, and a `StorageMode`
that tells the queries whether to store hydrated objects or raw JSON. `Caching/CacheKeyBuilder.cs`
makes the keys: readable, deterministic, order-independent, with filters hashed and the model type
appended only in hydrated-object mode.

`Kontent.Ai.Delivery.Caching` implements the contract over FusionCache (`FusionCacheManager.cs`) in
two shapes: memory, storing hydrated objects, and hybrid, storing raw payloads in a memory tier in
front of an `IDistributedCache`, with an optional backplane. Dependency keys are FusionCache tags.
Tag retention covers entry lifetimes and limits per-query overrides. Tag reads fail open when the
distributed store is down. Invalidation returns `false` if it cannot reach every tier. The key prefix
includes the environment ID to isolate environments sharing one Redis instance.

## Logging

`Logging/LoggerMessages.cs` holds every message as a source-generated `LoggerMessage`, with ids in
`LogEventIds.cs` grouped by area. Some failures the SDK works around rather than surfaces - an embedded
item the response does not carry, an error body it could not parse - are logged at Debug under
`Kontent.Ai.Delivery`, so a production investigation can turn them on without a code change.
FusionCache's own diagnostics go under its category when the application's logger factory is
registered.

## Tests

`Kontent.Ai.Delivery.Tests` is organised by the areas above. `Fixtures/` holds recorded API responses;
most tests run the real client over `MockHttpMessageHandler` so the handler chain and converters are
exercised, not stubbed. `Caching/` covers both managers with the in-memory distributed cache and a
switchable one for outages; the Redis tests run in CI against a service container and are skipped
elsewhere. The shared source under `src/common/` has its own tests under `src/testing/`, compiled into
each SDK's test project so the same assertions run against each assembly's copy.

Coverage is enforced per test project by a coverlet threshold in its `.csproj`; slopwatch runs over
the tree in CI with `.slopwatch/config.json` holding the suppressions, each with its reason.
