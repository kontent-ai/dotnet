# Kontent.Ai.Sync

Entries before the move to this monorepo were imported from the GitHub Releases of
[kontent-ai/sync-sdk-net](https://github.com/kontent-ai/sync-sdk-net).

## Unreleased

## 2.2.1 (2026-12-29)

### Fixed

- **Every .NET 11 application can install the package again.**

  Restoring 2.2.0 in a `net11.0` project could fail with a package downgrade error (`NU1605`), for example in a console application. ASP.NET Core projects were not affected. The package no longer references `Microsoft.Extensions.DependencyInjection` and `Microsoft.Extensions.Options.ConfigurationExtensions` directly; both are still installed through its other dependencies. If you added a direct reference to work around the error, you can remove it.

## 2.2.0 (2026-12-28)

### Changed

- **A cancellation your own HTTP handler throws is a failed result.**

  When a handler you add throws `OperationCanceledException` although the caller did not cancel, for its own timeout for example, the call now returns a failed result. It used to throw. Cancelling your `CancellationToken` still throws.

### Fixed

- **A response body that stops arriving no longer hangs the call.**

  The SDK read the response body after its timeouts and retries had ended, so a body that stalled hung the call. For an error response, cancelling the token did not end it either. The body is now read as part of the attempt: `SyncOptions.Timeout`, the 30-second limit per attempt and your `CancellationToken` all cover it, and a stalled or interrupted body is retried.

  When the body of a successful response never arrives in full, the result fails with status code `0`, as it does when no response arrives. An error response whose connection breaks mid-body keeps its status, without the error details, and is retried when that status is. A failed result has no `SyncToken`; continue from the token you sent.

  A body that takes longer than 30 seconds to arrive is now cut off and retried, so a slow download that used to succeed can fail. To allow more time per attempt, supply your own pipeline through `ConfigureResilience`.

### Dependencies

- **Refit moves to 18.2.1, and the `Microsoft.Extensions.*` 10.0 packages to 10.0.16.**

  If your application also uses `Kontent.Ai.Delivery` or `Kontent.Ai.Management`, upgrade them together, each to a version that depends on Refit 18. An application gets one version of Refit, and a release built on Refit 15 fails on Refit 18, for example with `MissingMethodException`. NuGet does not warn about it.

  This includes an SDK that another package brings in: `Kontent.Ai.AspNetCore` depends on Delivery, and `Kontent.Ai.ModelGenerator.Core` on Delivery and Management. Reference the upgraded SDK directly in that case.

  An application that references Refit itself must move to 18 too.

## 2.1.0 (2026-11-09)

### Added

- **A failed result for an unreadable success response carries its token.**

  When the API answers with a `2xx` whose body does not match the SDK's models, `SyncToken` on the failed result
  is now the token that response carried. Requesting the same page again fails the same way, so this token is the
  way past it. Continuing from it skips that page's changes. Every other failure still carries no token.

### Changed

- **Reloading `ApiMode` or an endpoint takes effect on restart.**

  The endpoints were documented as read once, but a reload could still move requests between the preview and
  production hosts. A sync token belongs to the feed that issued it, so switching feeds at runtime sent the token
  to a feed it did not come from. `ApiMode`, `ProductionEndpoint` and `PreviewEndpoint` are now read when the
  client is created. A reloaded `ApiKey` or `EnvironmentId` still takes effect on the next request. To switch
  feeds, restart and initialize again.

- **A success response without a continuation token is a failed result.**

  It threw `InvalidOperationException` instead, from the middle of `EnumerateDeltaAsync` too, where every other
  failure ends the walk as a yielded result. It is now a failed result with the response's status code and no
  token, and an empty `X-Continuation` value counts as missing; before, it was accepted as an empty token and the
  next request threw `ArgumentException`. A `catch (InvalidOperationException)` around sync calls no longer fires
  for it; check `IsSuccess`.

### Fixed

- **A JSON error body that is not the API's envelope keeps its details.**

  A failed response whose body was JSON but not the API's error envelope, such as a proxy's or the CDN's, was
  reported as `"Unknown error"`, dropping the status and the body. Its `Error.Message` now carries the HTTP status
  and the response body, as a non-JSON error body's already did.

- **A delta response missing a collection fails instead of reporting no changes.**

  The 2.0.0-rc.3 notes said a response missing one of the four collections would fail, but each defaulted to
  empty. A missing or renamed collection read as "nothing changed", and a walk could carry its token past
  changes it never saw. It now fails like any other response the SDK cannot read, carrying the response's token.

- **Reloading a custom endpoint no longer sends requests without the API key.**

  After a reload away from a custom endpoint, requests kept going to the old host and lost their
  `Authorization` header. Requests now always go to the endpoint the client was created with, authenticated.

- **An unrecognized change type no longer fails the whole page.**

  The Sync API may add change types without notice. One the SDK did not know failed the page it arrived in, and
  since the failed result carried no token, every later request for that page failed too. Unrecognized change
  types now read as the new `ChangeType.Unknown`, and the entry still identifies its entity; handle it wherever
  you switch on `ChangeType`. A numeric `change_type` now fails the page instead of reading as an undefined
  enum value.

## 2.0.0 (2026-09-16)

The first stable release of the **2.x** line. Targets `net10.0` and Sync API v2.

Coming from **1.x**: `Kontent.Ai.Sync.Abstractions` is folded into the main package, the four delta
interfaces collapse into one `SyncChange<TData>` with a typed payload, and paging is a stream you
enumerate with `EnumerateDeltaAsync` rather than a call that buffers everything. `SyncToken` is
non-nullable, and registration is one builder.

Full migration: [1 → 2](https://github.com/kontent-ai/dotnet/blob/main/src/sync/docs/upgrade/1-to-2.md). Coming from the sync methods that used to
live in `Kontent.Ai.Delivery` — removed in Delivery 19.0 — start at the same guide.

The sections below list what changed since `2.0.0-rc.3`; the `rc` entries further down record the rest
of the line.

### Added

- **`TuneRetry` adjusts default retries without replacing the pipeline.**

  `ISyncClientBuilder.TuneRetry` receives initialized retry options, so changing the attempt count preserves the SDK's retry predicates and `Retry-After` handling. Callbacks run in registration order; `ConfigureResilience` still replaces the pipeline and bypasses tuning.

### Fixed

- **A missing default client no longer reports the internal `'Default'` name.**

  `ISyncClientFactory.Get()` resolves the client registered without a name, which the SDK files under an internal key. When none was registered the error named that key and advised `AddSyncClient("Default", ...)` - a call that registers an ordinary named client and then collides with the unnamed registration. It now says to call `AddSyncClient(...)` without a name. Registering the default twice reports it as a default rather than as a name clash. Errors for explicitly named clients are unchanged.

## 2.0.0-rc.3 (2026-09-08)  _(prerelease)_

### Breaking changes

- **`AddSyncClient` takes a builder, and `SyncClientBuilder` is `SyncClient.Create`.**

  Eleven overloads become three - `AddSyncClient(configure)`, `AddSyncClient(name, configure)` and `AddSyncClient(options, configure)` - all taking an `Action<ISyncClientBuilder>`. The builder exposes `Options` (an `OptionsBuilder<SyncOptions>`), `HttpClient` (an `IHttpClientBuilder`), `ConfigureResilience`, and `Services` / `Name` for anything attached by hand. `SyncClientBuilder`, `ISyncOptionsBuilder` and `SyncOptionsBuilder` are removed: `SyncClient.Create(configure)` and `Create(options, configure)` take the same builder over a private container the client owns, and the options builder's `UsePreviewApi`, `UseProductionApi` and `UseCustomEndpoint` survive as extension methods on `SyncOptions`. The obsolete `UseSecureApi(key)` goes with the builder.

  ```csharp
  // Before
  services.AddSyncClient(o => o.EnvironmentId = "…");
  services.AddSyncClient("preview", configuration, "Sync:Preview", configureResilience: p => …);
  await using var client = SyncClientBuilder.WithOptions(b => b.WithEnvironmentId("…").UsePreviewApi("…").Build()).Build();

  // After
  services.AddSyncClient(sync => sync.Options.Configure(o => o.EnvironmentId = "…"));
  services.AddSyncClient("preview", sync =>
  {
      sync.Options.BindConfiguration("Sync:Preview");
      sync.ConfigureResilience(p => …);
  });
  await using var client = SyncClient.Create(sync => sync.Options.Configure(o => { o.EnvironmentId = "…"; o.UsePreviewApi("…"); }));
  ```

  `SyncOptions.CopyTo` is public so a named client can take a pre-built instance: `sync.Options.Configure(instance.CopyTo)`. The default client's options are also the unnamed `IOptions<SyncOptions>`, so code that reads the SDK's options keeps working. Invalid options throw `OptionsValidationException` from `Create`, where `SyncClientBuilder.Build()` threw `ValidationException`, so a `catch (ValidationException)` around standalone construction must change. Anything chained after `AddSyncClient` runs after the SDK's own setup. Section 9 of the 1 → 2 upgrade guide maps every removed form.

- **`SyncChange<TData>.Data` is `required` and no longer nullable.**

  The Sync API documents `data` as required on all four delta objects, deletions included, yet the SDK typed it `TData?` and the README taught that it was null for deletions. Drop the `?`:

  ```csharp
  // Before
  var codename = item.Data?.System.Codename;

  // After
  var codename = item.Data.System.Codename;
  ```

  A response that omits `data` now fails as an unsuccessful result carrying the deserialization exception, and so does one missing any of the four delta collections, which are required too.

- **`SyncLanguageSystem.Id`, `.Name` and `.Codename` are `required` and no longer nullable.**

  The API reference leaves the three unmarked, but a language without an id, a name or a codename is not something the API can describe, and the other three payloads already model the same invariant as required. A response missing one now fails as an unsuccessful result. Drop the `?` and any null checks.

### Added

- **`SyncOptions.Timeout` bounds the whole call.**

  The ceiling on a request was decided inside the SDK, and a pipeline supplied through `ConfigureResilience` was still cut off at `HttpClient`'s 100-second default; a container-free client had no recourse at all. `Timeout` is unset by default and always wins when set; `Timeout.InfiniteTimeSpan` removes the ceiling. It outranks `Retry-After`: the API's backoff is honoured until the budget runs out.

  ```csharp
  services.AddSyncClient(sync => sync.Options.Configure(o => { o.EnvironmentId = "…"; o.Timeout = TimeSpan.FromMinutes(5); }));

  // or, container-free
  await using var client = SyncClient.Create(sync => sync.Options.Configure(o => { o.EnvironmentId = "…"; o.Timeout = TimeSpan.FromMinutes(5); }));
  ```

### Fixed

- **Standalone clients are built through the same registration as container-resolved ones.**

  `SyncClient.Create` now runs the same `AddSyncClient` registration inside a private container the client owns, so a standalone client gets a bounded connection lifetime and the HTTP client factory's diagnostics. Two observable differences: pooled connections close when the factory releases the handler rather than at disposal, and the `SyncOptions` instance handed to `Create(options)` is copied, so a change made to it afterwards no longer reaches the client. To rotate a key, build a new client or reconfigure the options through a container.

- **The `X-KC-SOURCE` header falls back to the calling assembly's name.**

  `[assembly: SyncSourceTrackingHeaderAttribute(null!, 1, 2, 3)]` composed the header as `";1.2.3"`. It now falls back to the assembly's own name, as it already did when the version came from the assembly.

- **Cancellation during body reading throws instead of failing the result.**

  Refit captured it with the 2xx status already in hand, so it arrived as "the response body could not be read" with the cancellation buried in `Error.Exception`, and `Task.IsCanceled` stayed unset. It now throws `OperationCanceledException`, matching the Delivery and Management SDKs.

- **Walking the delta feed stops if the API repeats a continuation token.**

  A response that returned the token just used, with changes still in the page, would have re-requested that page indefinitely. The enumeration now ends there, leaving the caller a token it can resume from.

- **`SyncOptions` describes what its properties do.**

  The two endpoint properties were documented as a "format" when they are plain base URLs. `EnableResilience` now records that it is read once when the pipeline is built and that switching it off restores `HttpClient`'s 100-second ceiling. `Validate`'s summary no longer claims that yielding is what runs the attribute-based validations.

- **`IError.ErrorCode` is the API's error code again, not the HTTP status.**

  Every failed result stamped the HTTP status into `ErrorCode` when the API supplied none, so an API error code of 429 was indistinguishable from an HTTP 429. It is now null unless the error envelope contained one, matching the Delivery and Management SDKs.

- **A success status with an unreadable body is reported as such.**

  A 2xx whose payload did not match the delta models produced `Unknown error` with `ErrorCode` 200. It now says: *"The Sync API returned a success status but its response body could not be read: JSON deserialization for type … was missing required properties including: 'data'."*

- **`Error.Exception` has the same type on every failure path.**

  A body that was not the error envelope produced an `AggregateException` wrapping the request and parse failures, while every other path produced the `ApiException`. It is always the request failure now; the parse failure is still described in `Error.Message` alongside the raw body.

### Dependencies

- **Refit moves to 15.2.0, and the `Microsoft.Extensions.*` packages to 10.0.11.**

  Refit 15 adds a keyed registration for source-generated clients, which replaces the one the SDK hand-rolled. The package's Refit floor moves with it, so an application pinning Refit 14 alongside this package must move to 15.

- **`Microsoft.Extensions.Configuration` and its binder are no longer direct dependencies.**

  Nothing in the package used `Microsoft.Extensions.Configuration` or `Microsoft.Extensions.Configuration.Binder`. `Options.BindConfiguration` on the builder works unchanged through `Microsoft.Extensions.Options.ConfigurationExtensions`; an application that relied on the transitive reference must add `Microsoft.Extensions.Configuration` itself.

### Internal

- **The JSON options no longer configure what the wire models already settle.**

  Every model names its own properties and `ChangeType` names its own converter, so the snake_case policy and the enum converter applied to nothing. Case-insensitive property matching stays, as in the Management and Delivery SDKs.

## 2.0.0-rc.2 (2026-08-12)  _(prerelease)_

### Fixed

- **The named-options accessor requires the client name it reads.** It accepted a null name and fell back to the unnamed registration, which only exists when a default client was registered — so on a named-only setup that path would have resolved a `SyncOptions` nobody configured and built requests against a blank environment rather than failing. No caller passed null; the parameter is now non-nullable, matching the Delivery SDK's equivalent.

- **The pass-through `CreateRefitSettings` wrapper is gone**, along with its summary describing a customization hook that had been removed.

- **The Refit settings no longer configure a query string this API does not have.** A collection format and URL key formatter were carried over from the Delivery SDK, but the sync endpoints send the environment in the path and the continuation token in a header — there is no query parameter for either setting to apply to.

- **`SyncClientBuilder`'s remark matches its signature**, which returns the concrete `SyncClient` — that is what makes the client it hands back disposable.

- **`ChangeType` serializes the value the API sends.** Its own converter took precedence over the SDK's and carried no naming policy, so writing a delta produced `"Changed"` where the wire uses `"changed"` — reading was unaffected, being case-insensitive, so this only surfaced for a consumer re-sending what they had read. Each member now states its wire name.

- **The client factory no longer relabels an exception that came from your own registration.** `Get(name)` caught `InvalidOperationException` and reported it as a missing client, so a `configureHttpClient` that rejected its input came back as "No sync client registered with name '…'". A genuinely missing registration still says so.

- **The 1.0 → 2.0 upgrade guide's first paragraph no longer links to a guide that was retired.**

- **`SyncOptionsBuilder.Build` copies by reflection rather than property by property.** It listed the properties it carried, which keeps compiling when an option is added and silently stops carrying it — a value the caller set that the client never sees.

- **The `X-KC-SOURCE` header keeps naming the integration that made the call.** Attribution matched the SDK assembly by full name, which carries the version — and nothing pins `AssemblyVersion`, so the reference an integration recorded when it was built stopped matching on the first SDK release after that. The header then went silently missing for every consumer who had not rebuilt. Matching is now by simple name.

- **A request is bounded again when the SDK's own resilience pipeline is not the one installed.** `HttpClient.Timeout` was set to `Timeout.InfiniteTimeSpan` unconditionally, on the premise that the resilience pipeline owns timing - but the 30-second per-attempt timeout that premise rests on exists only while `EnableResilience` is left on and no `configureResilience` hook replaces the default pipeline. Setting `EnableResilience = false`, or supplying a pipeline that adds no timeout of its own, therefore left a call with no attempt timeout, no overall timeout and no ceiling of any kind, so a connection that stopped responding hung the caller indefinitely. This affected both the container-registered client and the container-free one, which builds its own transport. The ceiling is now lifted only for the default pipeline; otherwise `HttpClient`'s 100-second default applies, as it did in 1.0. A custom pipeline that legitimately needs longer can raise it through `configureHttpClient`.

- **An attempt the resilience pipeline timed out is now retried instead of failing the whole call.** The default pipeline wraps retry around a 30-second per-attempt timeout, so a hung attempt reaches the retry as Polly's `TimeoutRejectedException` - a type the SDK's transient classifier did not recognise. The single situation that per-attempt timeout exists for, a connection that stops responding and that a fresh attempt would recover from, therefore failed the whole call after 30 seconds with no retries at all.

## 2.0.0-rc.1 (2026-08-07)  _(prerelease)_

Targets .NET 10, moving from `net8.0` to `net10.0`, and Refit's transport is upgraded across four major
versions. The SDK also becomes a single package: `Kontent.Ai.Sync.Abstractions` is folded in.

The API changes too. Paging through the sync feed becomes a stream you enumerate, terminating on the
signal the API actually sends rather than on an inferred page size; the result contract splits so that
initialization stops pretending to return content; and disposal moves off the client interface onto the
client that owns resources. Most consumers touch one loop and nothing else.

See the [1.0 → 2.0 upgrade guide](https://github.com/kontent-ai/dotnet/blob/main/src/sync/docs/upgrade/1-to-2.md) for the migration, change by change.

### Breaking changes

- **`Kontent.Ai.Sync.Abstractions` is gone; everything it held now ships in `Kontent.Ai.Sync`, in the `Kontent.Ai.Sync` namespace.** The split existed so contracts could be referenced without the client, and nothing ever did that — the package's only consumer was `Kontent.Ai.Sync` itself. Meanwhile a third of it was not abstract at all (`SyncOptions`, `ApiMode`, `SyncOptionsExtensions`), and keeping the contracts in a separate assembly is what forced every response model to exist three times: a public interface, an internal record, and an explicit reimplementation. The Management SDK reached the same conclusion and never split.

  Drop the package reference and change one `using`:

  ```csharp
  // Before
  using Kontent.Ai.Sync;
  using Kontent.Ai.Sync.Abstractions;

  // After
  using Kontent.Ai.Sync;
  ```

  Every type keeps its name and its members; only the namespace and the assembly change. There is no compatibility shim: a stale `Kontent.Ai.Sync.Abstractions` reference fails to compile rather than resolving to a package that will never be updated again. That package is delisted at 2.0.
- **The four delta entry types collapse into one generic `SyncChange<TData>`, and `Data` is now typed.** `ISyncItem`, `ISyncType`, `ISyncLanguage` and `ISyncTaxonomy` declared exactly the same two members and were backed by four identical records — while the thing that genuinely differs between them, the payload, was hidden behind `object?`. The split was in the wrong place: every delta the API returns shares one envelope, and none of them share a payload.

  ```csharp
  // Before — same shape four times, payload opaque
  foreach (ISyncItem item in page.Value.Items)
  {
      var data = item.Data;               // object?, a JsonElement at runtime
  }

  // After
  foreach (SyncChange<SyncItemData> item in page.Value.Items)
  {
      var codename = item.Data.System.Codename;
      var when     = item.Timestamp;
  }
  ```

  `SyncItemData`, `SyncTypeData`, `SyncLanguageData` and `SyncTaxonomyData` model each `system` object as the API documents it. They are deliberately not one type: a content item carries `collection`, `language`, `type` and workflow state, while a language carries three properties and no `last_modified` at all. `SyncTypeData` and `SyncTaxonomyData` happen to match today and are still separate, because the API may extend either alone.

  The deprecated `sitemap_locations` array is not modelled. It is scheduled for removal, and leaving it out means that removal changes nothing here.
- **`net8.0` → `net10.0`.** There is no multi-targeting, so a project on .NET 8 cannot install this release at all — restore fails with `NU1202: Package Kontent.Ai.Sync is not compatible with net8.0`. Move to .NET 10 first.
- **`InitializeSyncAsync` returns `ISyncResult` instead of `ISyncResult<ISyncInitResponse>`, and `ISyncInitResponse` is removed.** Initialization establishes a starting point rather than returning content — the useful output has always been the token, on `SyncToken`. `ISyncInitResponse` was an interface with no members, so `Value` was an object you could hold but never read. `ISyncResult` is new and non-generic, and `ISyncResult<T>` now derives from it, adding only `Value`; this mirrors `IManagementResult` / `IManagementResult<T>` in the Management SDK. Every other member is unchanged and still reachable on both.

  ```csharp
  // Before
  ISyncResult<ISyncInitResponse> init = await syncClient.InitializeSyncAsync();

  // After — or simply var, as every example in the README uses
  ISyncResult init = await syncClient.InitializeSyncAsync();
  await SaveTokenAsync(init.SyncToken);   // unchanged
  ```

  `GetDeltaAsync` and `EnumerateDeltaAsync` are untouched, including `page.Value.Items`. Initialization also no longer deserializes a response body: success now depends on the status code and the continuation token alone, so an unreadable body on an endpoint whose body is irrelevant can no longer fail the call.
- **The client interfaces no longer carry `IDisposable` / `IAsyncDisposable`; the concrete clients do.** Disposal exists for one situation - a client built outside a container, which owns its own transport and must release it. Putting it on the interface meant every consumer holding `ISyncClient` was offered a `Dispose()` that, on the container path, released nothing and must not be called: the container owns that lifetime. `SyncClientBuilder.Build()` now returns the concrete `SyncClient`, which is `IDisposable` and `IAsyncDisposable`, so disposal stays available exactly where it means something.

  `await using var client = SyncClientBuilder…Build();` is unchanged, and so is every DI usage. The only code that breaks widened the builder result to the interface and then disposed it:

  ```csharp
  // Before - no longer compiles, because the interface has no Dispose
  ISyncClient client = SyncClientBuilder…Build();
  client.Dispose();

  // After - keep the concrete type, or just use var
  var client = SyncClientBuilder…Build();
  client.Dispose();
  ```

  Container-resolved clients are still disposed by the container, which checks the runtime type rather than the registered service type - so nothing changes there.
- **`SyncClientBuilder.ConfigureServices` is removed, replaced by `WithResilience`.** Building a client outside dependency injection no longer stands up a private service container: the client constructs the handler chain directly and owns the resulting `HttpClient`, matching how `ManagementClientBuilder` already worked. `ConfigureServices` existed only to reach into that container and has nothing left to configure. Replacing the resilience pipeline was the one thing it was realistically used for, so that is now a first-class `WithResilience(...)`, mirroring the DI overloads and the Management builder. Everything else is unchanged.

  This also removes a layer that existed only to make disposal work. Previously `Build()` returned a wrapper whose sole job was to delegate every method and dispose the container behind it; now the client itself owns its `HttpClient`, so disposing it releases exactly what it created. Clients resolved from a container are unaffected: the container owns their transport, and disposing one releases nothing.
- **`GetAllDeltaAsync` is replaced by `EnumerateDeltaAsync`, which returns `IAsyncEnumerable<ISyncResult<ISyncDeltaResponse>>`.** The old helper decided it had caught up when no collection in a response had reached 100 entries, a threshold published as `SyncConstants.MaxItemsPerEntityType`. The Sync API defines completion differently — [as an empty response](https://kontent.ai/learn/docs/apis/sync-api-v2/synchronization#synchronize-changes) — so the walk ended one request before the API had confirmed the feed was drained, on a condition inferred from a page size rather than read from the signal the API sends. The replacement stops on the empty response, and streams pages instead of buffering every one in memory. Bounding the walk moves to the caller, where `Take` or a `break` replaces `maxPages`.

  ```csharp
  // Before
  var all = await syncClient.GetAllDeltaAsync(syncToken, maxPages: 10);
  foreach (var page in all.Responses) { /* ... */ }

  // After
  await foreach (var page in syncClient.EnumerateDeltaAsync(syncToken).Take(10))
  {
      if (!page.IsSuccess) break;
      /* page.Value */
  }
  ```

- **`ISyncResult<T>.SyncToken` is no longer nullable, and a successful response without an `X-Continuation` header now throws.** The API issues a fresh token with every initialization and every delta, and it is the only way to make the next request — so a successful response without one leaves a caller holding data it can never continue from. That is now refused where the response is mapped, which covers `InitializeSyncAsync`, `GetDeltaAsync` and `EnumerateDeltaAsync` alike, with an `InvalidOperationException` naming the request. In exchange `SyncToken` is declared `string` rather than `string?`, matching `Value`: both are meaningful only when `IsSuccess` is true. Code that wrote `result.SyncToken ?? previous` can drop the fallback — it was dead once the guarantee existed. Nothing changes for callers that only read the token after checking `IsSuccess`.
- **`ISyncResult<T>.HasMoreChanges`, `SyncConstants` and `ISyncAllDeltaResult` are removed.** All three existed only to support the threshold above. With completion defined by the API's empty response, the sequence simply ends: there is no "are there more" flag to read, and no client-side page-size constant to keep in step with the server. Carry `SyncToken` from the last yielded result; when nothing is yielded, the token you passed in is still current.
- **The `configureRefit` parameter is gone from all three `AddSyncClient` overloads.** The hook exposed the transport library's settings object, but everything reachable through it was load-bearing rather than configurable — the parameter-key formatter matches the API's casing, and the serializer options carry the converters the wire format requires. Overriding them broke requests silently. Delete the argument; the SDK's own tests only ever used it to assert the callback fired.

### Changed

- **Registering from `IConfiguration` can now customize the HTTP client and the resilience pipeline.** The configuration-based `AddSyncClient` overloads took no `configureHttpClient` / `configureResilience`, so binding options from configuration and replacing the retry pipeline were mutually exclusive. The workaround — binding by hand inside an `Action<SyncOptions>` — compiles and looks equivalent, but registers no change token, so `IOptionsMonitor` silently stops reloading. Both hooks are now available on every configuration overload, alongside the ones that already had them.
- **`AddSyncClient` gained the overloads its sibling SDKs already had**, so the three register a client the same way: options configured with access to the `IServiceProvider`, in both named and unnamed form. Nothing was removed, and existing calls are unaffected — this closes gaps rather than reshaping the surface.
- **`SyncOptions.DefaultConfigurationSectionName`** exposes the section name the configuration overloads bind by default, matching `ManagementOptions`. Design-time tools that resolve the SDK's configuration from the same sources can probe it instead of hard-coding the string.
- **Cancellation now throws; other transport failures are results.** Refit's upgrade changed the
  contract: exceptions raised in the HTTP pipeline are captured into the response rather than thrown.
  A network failure, DNS failure or resilience-pipeline rejection is therefore an unsuccessful result
  carrying the exception, consistent with how every other failure in this SDK is reported. Cancellation
  is the exception to that: when the caller's token fires, the `OperationCanceledException` is rethrown,
  so `Task.IsCanceled`, `Task.WhenAll` and cancellation handlers behave as they do everywhere else in
  .NET. Previously **all** of these threw. An expired `HttpClient.Timeout` is *not* cancellation, even
  though .NET surfaces it as a `TaskCanceledException`: the request was sent, so it is reported as a
  failed result like any other transport failure.
- **Transport failures report status `0`.** `ISyncResult` now carries `(HttpStatusCode)0` for that case rather than an invented code. Responses that did arrive are unaffected.

### Fixed

- **Every delta now carries its `timestamp`.** The API marks it required on all four delta objects and the SDK dropped it entirely, so there was no way to tell when a change happened — only that it had. It is exposed as `SyncChange<TData>.Timestamp`, a `DateTime` in UTC — matching how every other Kontent.ai SDK types a server-sent timestamp.
- **The configured retry pipeline can now run to completion.** `HttpClient`'s 100-second default bounds the *whole* call, retries and backoff included, and nothing raised it — so a pipeline allowed four 30-second attempts plus exponential backoff was silently cut off partway through the last one. The SDK's resilience pipeline already bounds each attempt, so it now owns timing outright and the transport-level ceiling is removed. Requests still stop when your `CancellationToken` fires.
- **Long-running applications pick up DNS changes instead of pinning the address resolved at startup.** The registered client is a singleton and takes its `HttpClient` from `IHttpClientFactory` once, so the handler chain it holds was never rotated — the factory only hands a fresh chain to a *new* `CreateClient` call. Connections now recycle every two minutes, matching the factory's own default handler lifetime. A sync walk is exactly the kind of process that stays up long enough for this to matter. Configuring your own primary handler via `configureHttpClient` still overrides this, as before.
- **Responses are now disposed once mapped, instead of every request leaking one until finalization.** Each call held its `HttpResponseMessage` open for the garbage collector to reclaim, which on a sync walk means one per page. Nothing the result carries is affected — Refit buffers the content, and header collections outlive disposal.
- **A failure resolving the `X-KC-SOURCE` header no longer breaks every later request.** The value is cached in a `Lazy<string?>`, and the resolution walks the call stack to attribute the calling package. An exception thrown during that walk was cached alongside the value and rethrown on every subsequent request for the lifetime of the process. Resolution failures are now contained and the header simply omitted, which was the intent.
- **An assembly with no informational version reports `0.0.0` in tracking headers rather than an empty version.** The build-metadata stripping ran after the fallback rather than before it, so a blank version survived as an empty string and travelled into the header. Only reachable for an assembly built without version attributes, which is not the case for anything this SDK ships.

### Dependencies

Shipped floors on `Kontent.Ai.Sync` moved up, all .NET 10 aligned:

- `Microsoft.Extensions.*` (`Configuration`, `.Binder`, `Logging.Abstractions`, `Options`, `.ConfigurationExtensions`, `.DataAnnotations`) **9.0.15** → **10.0.10**.
- `Microsoft.Extensions.Http.Resilience` **9.6.0** → **10.8.0**.
- `Refit` and `Refit.HttpClientFactory` **10.2.0** → **14.0.1**.



### Internal

Refit 14 builds request logic at compile time rather than by reflection. `ISyncApi` generates completely and gained that with no changes.


## 1.0.1 (2026-09-02)

### Dependencies

- **Refit moves to 10.2.0.**

  10.1.6 was withdrawn over a package signature issue; the floor moves past it. Released from the `net8` maintenance branch.

## 1.0.0 (2026-04-16)

First stable release of the **Kontent.ai Sync SDK for .NET**, targeting the [Sync API v2](https://kontent.ai/learn/docs/apis/openapi/sync-api-v2/).

### What's Changed Since 1.0.0-rc1

#### New Features

- **Standalone client**: `SyncClientBuilder` constructs a fully-wired `ISyncClient` without requiring a host DI container. Suitable for console apps, Azure Functions isolated workers, scripts, and tests. The returned client owns its dependencies and must be disposed.
- **Downstream source tracking**: `[assembly: SyncSourceTrackingHeaderAttribute]` lets libraries built on the Sync SDK opt into `X-KC-SOURCE` ecosystem analytics, mirroring the Delivery SDK's convention.

#### Fixes

- **`X-KC-SOURCE` header value** — previously echoed the SDK's own `X-KC-SDKID`, which is reserved for downstream tools. The header is now omitted unless a caller assembly declares `SyncSourceTrackingHeaderAttribute`.
- **Commit SHA leak** — SourceLink embeds the build commit SHA into `AssemblyInformationalVersion` (e.g. `1.0.0+<sha>`). The tracking headers now strip the `+metadata` suffix so only the semantic version reaches Kontent.ai.
- **Transitive CVE fix** — pinned `System.Text.Json` to 8.0.5 to address two High-severity advisories in the 8.0.0 transitive version ([GHSA-hh2w-p6rv-4g7w](https://github.com/advisories/GHSA-hh2w-p6rv-4g7w), [GHSA-8g4q-xg66-9fp4](https://github.com/advisories/GHSA-8g4q-xg66-9fp4)).

#### Improvements

- **CI vulnerability audit** — `dotnet list package --vulnerable` now runs on every PR/push and fails the build on any reported advisory.
- **Expanded test coverage** — resilience pipeline classifiers, `Retry-After` delta respect, trusted-host auth stripping with custom endpoints, and tracking header composition (including SHA-strip regression guard).
- **Explicit `PackageId`** declared on both shippable projects for defensive metadata.

### Migration from Legacy (Delivery SDK-based) Sync

A step-by-step guide shipped as `docs/upgrade-guide.md` at the time; it was retired once Delivery 19.0 removed the built-in sync it migrated from. See the repository history at the `sync-v1.0.0` tag if you need it.

### Installation

```bash
dotnet add package Kontent.Ai.Sync --version 1.0.0
```

### Requirements

- .NET 8.0 or later
- Kontent.ai environment with Sync API access

**Full Changelog**: https://github.com/kontent-ai/sync-sdk-net/compare/1.0.0-rc1...1.0.0

## 1.0.0-rc1 (2026-02-24)

First release candidate of the **Kontent.ai Sync SDK for .NET**, targeting the [Sync API v2](https://kontent.ai/learn/docs/apis/openapi/sync-api-v2/).

> [!IMPORTANT]
> This is a release candidate. The API surface is considered stable, but breaking changes may still occur before the final 1.0.0 release.

### What's Changed Since 0.0.3

#### Breaking Changes

- `ISyncResult<T>.StatusCode` changed from `int` to `HttpStatusCode`
- `IError.InnerException` replaced by `IError.Exception`
- `IError.Reason` and `SyncErrorReason` enum removed — use `ErrorCode`/`SpecificCode` instead
- `Kontent.Ai.Sync.Extensions` namespace removed — use `Kontent.Ai.Sync` for all `AddSyncClient` extensions

#### New Features

- **Configuration binding**: `AddSyncClient(IConfigurationSection)` overload for `appsettings.json` support
- **Builder API**: Fluent configuration with `WithEnvironmentId()`, `UsePreviewApi()`, `UseSecureApi()`, and more
- **Default client access**: `ISyncClientFactory.Get()` without a name returns the default client
- **Response headers**: `ISyncResult<T>.ResponseHeaders` exposes full HTTP response headers
- **Input validation**: Builder methods reject null/empty/whitespace values at registration time

#### Improvements

- Resilience pipeline aligned with Delivery SDK standards, including `Retry-After` support for `429`
- Stricter named client validation — null, empty, whitespace, and duplicate names are rejected at registration

### Migration from legacy, delivery-sdk-based sync functionality

A step-by-step guide shipped as `docs/upgrade-guide.md` at the time; it was retired once Delivery 19.0 removed the built-in sync it migrated from. See the repository history at the `sync-v1.0.0` tag if you need it.

### Installation

```bash
dotnet add package Kontent.Ai.Sync --version 1.0.0-rc1
```

### Requirements

- .NET 8.0 or later
- Kontent.ai environment with Sync API access


**Full Changelog**: https://github.com/kontent-ai/sync-sdk-net/compare/0.0.3...1.0.0-rc1

## 0.0.3 (2025-11-13)

### What's changed?

- Fixed faulty enum and interface deserialization resulting in deltas not being deserialized properly

**Full Changelog**: https://github.com/kontent-ai/sync-sdk-net/compare/0.0.2...0.0.3

## 0.0.2 (2025-11-07)

This is the first standalone release of the **Kontent.ai Sync SDK for .NET**, enabling efficient synchronization of content changes from your Kontent.ai projects using the [Sync API v2](https://kontent.ai/learn/docs/apis/openapi/sync-api/).

>[!IMPORTANT]
>This SDK is released as beta. Breaking changes may happen before official release.

>[!NOTE]
>Version 0.0.1 was missing an important commit due to human (mine...) error. 0.0.2 is to be treated as the first working release.

### What's New

This is the first standalone release of the **Kontent.ai Sync SDK for .NET**, enabling efficient synchronization of content changes from your Kontent.ai projects using the [Sync API v2](https://kontent.ai/learn/docs/apis/openapi/sync-api-v2/).

### What's New

Previously, Sync API functionality was included in the Delivery SDK (last available in [v18.3.0](https://github.com/kontent-ai/delivery-sdk-net/releases/tag/18.3.0)). Starting with Delivery SDK v19, sync functionality has been extracted into this dedicated package to:

- Provide a focused, lightweight SDK specifically for synchronization workflows
- Enable independent versioning and feature development
- Support Sync API v2 exclusively (v1 deprecated)

### Key Features

- **Three API modes**: Public, Preview, and Secure production access
- **Automatic pagination**: `GetAllDeltaAsync` helper for fetching all changes
- **Structured error handling**: Categorized error reasons for precise error handling
- **Resilience built-in**: Retry policies with exponential backoff using Polly
- **Multi-tenant support**: Named clients via factory pattern

### Installation

```bash
dotnet add package Kontent.Ai.Sync
```

### Migration from Delivery SDK

If you're currently using sync functionality from Delivery SDK v18.x, refer to the [README](https://github.com/kontent-ai/dotnet/blob/main/src/sync/README.md) for complete setup instructions with the new standalone SDK.

### Requirements

- .NET 8.0 or later
- Kontent.ai environment with Sync API access
