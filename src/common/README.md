# Shared source

Infrastructure that the Delivery, Management and Sync SDKs each need an identical copy of.

**This is not a product and not a package.** It has no project file, no version, no changelog, and
it does not appear in `eng/products.json`. The files here are compiled *into* each SDK assembly as
`internal` types via `<Compile Include>`, the same way `src/libraries/Common` works in dotnet/runtime.

## Why source and not a `Kontent.Ai.Core` package

The three SDKs version and release independently (`eng/Versions.props`, tag-routed releases). A shared
runtime package would sit at the bottom of that graph and every product would have to declare a floor
on it — so each change to shared code would become: release core, then a separate PR raising three
floors (see the rules at the top of `Directory.Packages.props`), then release three SDKs.

Shared *source* costs none of that, and it has a property a shared package does not: behaviour is
frozen at the version each SDK shipped. Patching a shared package would silently change the runtime
behaviour of already-released SDKs for any consumer resolving a higher patch.

The trade is that a fix here does not reach consumers until each SDK ships. That is the intended
trade — three tags from one pull request is exactly what the monorepo bought.

## Rules

1. **Internal only.** Nothing here may be `public`. These types are duplicated into three assemblies;
   making one public would put the same type name in three packages. Public contracts stay in their
   product, even when they look identical (see the `IError` triplet).
2. **No product types.** A file here may not reference `DeliveryOptions`, `ISyncClient`,
   `ManagementClient` or anything else product-specific. If a helper needs product context, it takes
   it as a parameter. That constraint is what keeps this directory from growing into a framework.
3. **File granularity is opt-in.** Each project lists the files it uses explicitly. A file included by
   two of the three products is normal and correct — do not add a member to a shared file just so a
   third product can compile it unused.
4. **Deliberate divergence stays visible.** Where a product genuinely needs different behaviour
   (which Management endpoints break the by-method retry rule), it keeps its own code and says why. Shared source is for what is *identical*, not for what could be unified with enough
   parameters.

## `Clients/`

The client registration every SDK runs: `ClientBuilder<TOptions>` is what each product's public
`I…ClientBuilder` is implemented over, and `ClientRegistration` is the sequence - the duplicate check,
validated options, one keyed generated Refit client per transport with its base address, ceiling,
resilience gate, handlers, response buffering and connection recycling, then the keyed client and its
factory. A product supplies a `TransportRecipe<TOptions>` per transport and its handlers; it does not repeat the sequence.
The order in `ClientRegistration` is the contract, and it is the same for a container the application
owns and for the private one a product's `Create` builds.

`OwnedClients` builds that private container and disposes it when the client cannot be created.
`OwnedResources` is what the client then holds, so that disposing it releases the container once.

`ClientRegistration` depends on `OptionsCopier<TOptions>`: the mirror that serves the default client's
options under the unnamed `IOptions<T>` copies the named values across with it. A product that
compiles `Clients/` must therefore compile `OptionsCopier.cs` too, or see it through
`InternalsVisibleTo` as Delivery does from its Abstractions assembly - a second copy in the same
assembly would be the ambiguity the compiler reports as CS0436.

Two details of the sequence are easy to undo by accident. The transport's closures capture a
`ResilienceConfiguration` holder - the replacement callback and ordered retry tuning callbacks -
rather than the builder, so the handler chain does not keep the service collection reachable. And for
the default client a change-token source registered under the unnamed name composes the tokens of every source registered
under the client's name, which is what makes the unnamed copy follow the named options' configuration
reloads; the copy is validated on read but not at startup, since the mirror already validates through
the named factory.

## Consuming a file

`$(KontentCommonPath)` is defined in the root `Directory.Build.props`.

```xml
<ItemGroup>
  <Compile Include="$(KontentCommonPath)Http\HttpRetryPredicates.cs" Link="Common\HttpRetryPredicates.cs" />
</ItemGroup>
```

The `Link` keeps the file visible under a `Common` folder in the IDE instead of at the project root.

`RefitResponses.cs` takes `Refit` from the consuming project's `GlobalUsings.cs` rather than declaring
its own `using`, because all three SDKs already declare it globally and a duplicate would warn as
IDE0005 in every one of them. A project that includes the file without that global using gets a compile
error naming the missing type.
