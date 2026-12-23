# AGENTS.md

Guidance for coding agents working anywhere in this repository. `CLAUDE.md` files are one-line pointers to the `AGENTS.md` next to them, so this is the only copy to edit.

## What this repository is

The Kontent.ai **.NET monorepo** — every official Kontent.ai .NET tool lives here, merged from formerly separate repositories. Each product keeps its own identity: its own version, changelog, README, docs, and release cadence. The monorepo buys shared infrastructure and atomic cross-product changes; it does **not** merge the products into one package or one version.

| Product | Path | Packages |
|---|---|---|
| Delivery SDK | `src/delivery` | `Kontent.Ai.Delivery` + Abstractions, Caching, SourceGeneration, Urls |
| Management SDK | `src/management` | `Kontent.Ai.Management` |
| Subscription SDK | `src/subscription` | `Kontent.Ai.Subscription` |
| Sync SDK | `src/sync` | `Kontent.Ai.Sync` |
| ASP.NET Core extensions | `src/aspnetcore` | `Kontent.Ai.AspNetCore` (depends on Delivery) |
| Model generator | `src/model-generator` | `Kontent.Ai.ModelGenerator` + Core (depends on Delivery and Management) |

`eng/products.json` is the machine-readable manifest of this table — version property, changelog path, projects, expected packages, and cross-product dependencies per product. Release tooling reads it; keep it in step with reality.

Products with their own `AGENTS.md` (e.g. `src/management/AGENTS.md`) carry product-specific conventions — read it before working there. A product file holds only what this file cannot say and the code does not make self-evident: architecture pillars, sanctioned divergences from siblings, live-API unknowns. It never repeats repo-wide style, build or release rules. For any product, its sibling products are canonical references: when a style or architecture question comes up, read how a sibling solved it first, and diverge only with a stated reason.

## Shared source, not shared packages

- **`src/common/`** — infrastructure the SDKs each need an identical copy of (retry predicates, tracking headers, Refit response reading). It is **not a product and not a package**: files are compiled *into* each SDK assembly as `internal` types via `<Compile Include="$(KontentCommonPath)...">`, the way `src/libraries/Common` works in dotnet/runtime. Nothing there may be `public` or reference product types; inclusion is per-file and opt-in. `src/common/README.md` has the full rules and the reasoning for source over a `Kontent.Ai.Core` package — read it before adding or changing anything there.
- **`src/testing/`** — the test-only counterpart (public-API approval printer, shared test infra). Nothing under it ships. Same rule: read its README before adding a copy of something.

## Target framework, language, and style

- **`net10.0`, single-target**, repo-wide — every product moved together; do not reintroduce older targets. SDK pinned via `global.json`.
- `LangVersion=latest`, `Nullable=enable`, `ImplicitUsings=enable`, analyzers, deterministic builds — all centralized in the **root** `Directory.Build.props`. Each `src/<product>/Directory.Build.props` must import the root file explicitly (MSBuild stops at the first `Directory.Build.props` it finds — the import is load-bearing).
- **Use modern C# actively**: primary constructors, file-scoped namespaces, `sealed` by default, `record` for DTOs, `required` members, collection expressions, `init`-only setters, pattern matching over `if`/cast chains, `ArgumentNullException.ThrowIfNull`.
- **Lean functional over pure OOP**: immutable records, expression-bodied and pure functions, LINQ pipelines over mutating loops, composition over inheritance hierarchies. No speculative abstraction layers or extensibility hooks nobody asked for.
- **KISS.** The simplest thing that works wins. A clever solution a future reader has to decode loses to a plain one.
- **Dates split by direction, deliberately.** A timestamp the API *sends* is `DateTime` — every Kontent.ai API emits UTC with a `Z`, so it deserializes to `Kind=Utc` and there is no ambiguity to resolve. A timestamp the caller *supplies* is `DateTimeOffset`, because a bare `DateTime` would be interpreted against whatever zone the code happens to run in. `DeliveryClient`, `ManagementClient`, `SyncClient` and the ASP.NET Core webhook models all follow this, and Delivery's filter API takes `DateTime` so read values pass straight into it.

  `DateTimeOffset` is an instant plus a *fixed offset*, not a time zone — it cannot represent `Europe/Prague` or DST. Where the API sends a zone it does so separately (`display_timezone`, an IANA name), and rendering local time means applying `TimeZoneInfo` to the UTC instant either way. So converting reads to `DateTimeOffset` buys a constant `+00:00` and nothing else. This has been raised more than once; it is decided.
- Avoid reflection unless genuinely necessary; cache anything reflective.

## Commenting standards

- **Good code is self-explanatory — do not overcomment.** XML docs belong on public consumer-facing surface (IntelliSense); private implementation does not need narration.
- **Only comment the non-obvious**: a hidden API constraint, a subtle invariant, a server-side quirk workaround, a decision whose rationale would surprise. If removing the comment would confuse nobody, don't write it.
- Do not annotate corrections or history in code — no "changed from X" comments; that belongs in the commit message at most.
- No dead code, no drifting `// TODO`s, no commented-out blocks, no references to dev-only notes or planning files from committed code.
- Do not add defensive code for impossible scenarios. Validate at external boundaries only (public API entry points, deserialized network payloads).

## Writing documentation

The commenting bar above applies to prose. **Short, to the point, only where needed.** Nobody reads a
README for the prose.

- **State the fact, not the case for it.** Rationale earns its place only when it stops a reader doing the wrong thing — that `DisableFor` diverges from the SDK's retry rule, that a preview client's cache bypass does not cover a CDN. Rationale that defends a decision we already made is padding; cut it.
- **Samples published to Kontent.ai Learn live in each test project's `CodeSamples` folder.** They are tests, published by `eng/scripts/sync-code-samples.cs`; read [CODE_SAMPLES.md](CODE_SAMPLES.md) before adding, renaming or changing one.
- **Every example compiles** against the current source. Extract the snippet and build it — do not hand-maintain approximations, and do not describe behaviour you have not run.
- **One authoritative place per answer.** A README section that restates a guide will contradict it. Link instead.

## Build system

- **Root `Directory.Build.props`** — repo-wide build settings, packaging metadata, `$(KontentCommonPath)`/`$(KontentTestingPath)`.
- **`Directory.Packages.props`** — Central Package Management for the whole repo. The `Kontent.Ai.*` entries are **declared dependency floors**, not mere pins: the version there lands in the published nuspec as the minimum a consumer may resolve. A floor must already be on nuget.org, so floors are raised in their own PR *after* the dependency ships — never in the batch that bumps it. The file's own header has the full reasoning.
- **`Directory.Build.targets`** — dual build modes. Default (`dotnet build`) compiles cross-product references against **published packages** at their declared floors — the relationship we actually ship. `/p:UseProjectReferences=true` flips them to in-repo ProjectReferences — the early-warning leg that surfaces sibling breaking changes in the PR that makes them. CI runs both legs, both blocking. Packing in source mode is refused by a structural guard (`KONTENT001`) because it would stamp sibling versions from `eng/Versions.props` instead of the declared floors.
- Build and test from anywhere with plain `dotnet build` / `dotnet test` — prefer commands without explicit paths.

## Versioning and releases — GitHub Actions are the source of truth

[RELEASING.md](RELEASING.md) describes the same machinery for maintainers; what follows is the agent's brief. The overlap is deliberate — nobody should have to open an agent instruction file to run a release — so a change to the workflows updates both, and user-facing instructions go only in RELEASING.md.

**`eng/Versions.props`** holds one version property per product (e.g. `<ManagementVersion>`); each `src/<product>/Directory.Build.props` applies its own. This file — not tags, not changelogs — is what the machinery trusts. A product that has never shipped is listed in `eng/products.json` without a property here, and *Prepare release* adds it with the first version. The workflows under `.github/workflows/` define the process; when in doubt about how releasing works, read them rather than guessing:

- **`ci.yml`** — build + test on every PR and push to `main`, `vnext` and `maintenance/**`, Ubuntu and Windows, both reference modes. A change that touches only `eng/Versions.props` and changelogs skips build and test and takes the CI result of the commit underneath, and *Release guardrails* renders the release notes of every new version.
- **`prepare-release.yml`** (manual dispatch) — one field per product, taking `prerelease`, `release`, `patch`, `minor`, `major` or an explicit version, empty to skip; it runs `eng/scripts/update-version.cs` to bump `eng/Versions.props` and promote each product's `CHANGELOG.md` `## Unreleased` section, then opens **one PR for the whole batch** against the dispatched branch and starts CI on it, because the run GitHub creates for a PR opened by a workflow waits for a maintainer's approval. It publishes nothing.
- **`release.yml`** (*Publish*, manual dispatch, after merging that PR) — packs and pushes every product whose declared version is missing from nuget.org, and records each as a `<product>-v<version>` tag and a GitHub Release with notes from the changelog. The tag is created *before* the first push so a version is bound to one commit, and the release stays a draft until every package and asset is up; a failed run is fixed by re-running that run, and a fresh dispatch from another commit is refused for that version. Defaults to a dry run that still builds, packs and renders the notes; a real run waits for CI to pass on its commit before tagging. It **refuses to publish** a product whose changelog has no entry for the version, whose cross-product floor is not on nuget.org (`eng/scripts/dependency-floors.cs` runs as a preflight), whose shipped projects have a dependency with a known high or critical advisory, or whose packed files are not exactly one package and one symbol package per `expectedPackages` entry (`eng/scripts/check-packages.cs`, which CI's *Pack validation* runs too); it pushes only the files that check listed. It decides nothing — the state of `eng/Versions.props` vs nuget.org does. From any branch other than `main` or `vnext` the products must be named, which is the hotfix path (`maintenance/*` branches). The job runs under the `nuget.org` GitHub environment, which holds the branch policy and any required approval, and the filename is pinned by the nuget.org trusted-publishing policy.
- **A product's first stable release publishes after the products it depends on.** Intra-product references are ProjectReferences and pack at the product's own version, but a cross-product floor is whatever `Directory.Packages.props` names - so publishing `aspnetcore` or `model-generator` in the same wave as `delivery` and `management` would ship a stable package declaring a prerelease dependency. Publish the depended-on products, raise the floors in their own PR, then publish the dependents; `release.yml` takes a product list for exactly this.
- **`dependency-floors.yml`** (scheduled, monthly) — reports how far the cross-product floors lag nuget.org. Deliberately not a CI gate: a floor is *meant* to lag; raise it only when the consuming code needs the newer API.

`eng/Scripts.Tests` runs the scripts under `eng/scripts` against throwaway fixture repositories, with a local stand-in for nuget.org, as part of the root `dotnet test`. A change to any of them adds its case there.

Plans, analyses, review notes and probe results are working material, not documentation: keep them in the root `scratch/` folder, which is gitignored, and never commit them. What survives of a plan is the code, its tests, the changelog entry and the docs it changed.

Upgrade guides live in `src/<product>/docs/upgrade/<from>-to-<to>.md`, one per major (ASP.NET Core's migration-doc convention): a breaking change is logged in the guide for the major in progress, a guide is frozen the day its major ships stable, and the next guide is opened by the first breaking change after that. Frozen means later minors and patches go in the changelog, not the guide; a statement that was wrong about the major it covers is still corrected. Skipping a major means reading the guides in sequence, so a guide never describes an API its own major did not ship.

So the full release flow is: merge feature PRs (each user-visible change adds to the product's `CHANGELOG.md` under `## Unreleased`) → run *Prepare release* → review and merge its PR → run *Publish*. Releases stay independent — a product can be published or abandoned without affecting the others.

Changelog entries have one shape across products, because `release-notes.cs` turns the entry into the GitHub Release page verbatim:

- A bullet opens with a **bold lead of at most a dozen words** that names the change, and nothing else on that line. Rationale, consumer impact and migration go in a paragraph of their own inside the bullet, after a blank line; code blocks stay where they are. Read the bold lines alone and the release should still make sense.
- Headings come from one set, in this order when present: `Breaking changes`, `Security`, `Added`, `Changed`, `Fixed`, `Dependencies`, `Internal`. Nothing else — a stray heading reaches the release page as is.
- **Links are absolute.** A relative link resolves in the repository and breaks on the release page, which has no base path. `release-notes.cs` rewrites `blob/main/` to `blob/<tag>/` when it renders, so the release page's own links land on the docs that shipped with it. That pins the first hop only — links *inside* the tagged guide still point at `main`, so a reader can step off the version by following one. Version-consistent navigation across the whole journey is unfinished.
- **A new stable major opens with an overview** — free-form prose between the `## <version>` heading and the first `###`, with no heading of its own. Everything below it describes the delta since the last prerelease, which is not what someone upgrading from the previous stable major needs. Four parts, in this order:

  1. What this is — the line, and the target framework.
  2. *Coming from `<previous stable major>`* — the changes a consumer has to act on, as prose rather than an inventory, with behavioural changes separated from compile-time ones.
  3. *Full migration* — a link to the upgrade guide, plus the chained one if a major can be skipped.
  4. Where the detail lives — that the sections below cover the delta since the last prerelease, and the prerelease entries below them keep the rest.

  Do not roll the prerelease entries up into it. They stay where they are, and the upgrade guide is already the curated version of that history.
- A breaking entry's paragraph keeps one order: what changed, what a consumer sees, what to do about it.

## Commits and PRs

- **Base a branch on `main` unless the work belongs to a long-running line.** `main` is the released state and the base for bug fixes, documentation and anything else that ships in a patch or minor. `vnext` carries long-term continuous work — the kind that spans many PRs and lands as a major, such as the move to .NET 10. `maintenance/**` is for hotfixes of an already-released major. Ask which of the three the change is before cutting the branch; after a release, `vnext` may lag `main` until the release is merged back.
- Commit messages: `TICKET-ID - Description` when a ticket exists (e.g. `EN-713 - Add component_types filter`); otherwise a concise lowercase summary matching branch history.
- PR descriptions follow `.github/PULL_REQUEST_TEMPLATE.md`: Summary, Consumer impact, Validation. `gh pr create --body` skips the template, so write those sections into the body yourself.
- Branch names are `<type>/<short-description>`, lower case and hyphenated (e.g. `docs/fix-delivery-upgrade-guides`). The type is a Conventional Commits type — `feat`, `fix`, `docs`, `refactor`, `perf`, `test`, `build`, `chore`, `ci` — or, when the work tracks a ticket, the ticket ID in that slot instead: `EN-713/add-component-types-filter`. `release/` and `maintenance/` are not free to use: the prepare-release workflow creates `release/batch-<date>-<run>` itself, and `maintenance/**` is the hotfix line CI and the publish workflow both key on.
- Keep each PR scoped: infra separate from per-product work; version bumps come only from the prepare-release workflow; floor raises in their own PR.
- Public API surface is gated per product by approval snapshots (Verify, printer shared from `src/testing`). Review a `.received.txt` diff line by line before accepting it — only for intended changes. Every shipped package has a gate except `Kontent.Ai.ModelGenerator`, which is `PackAsTool`: its contract is the command line, not a managed surface nobody references. Its arguments are covered by `ArgHelpers`/`Program` tests instead.

## Collaboration stance

- **Be critical, not compliant.** If a request conflicts with these principles, a product's conventions, or good design, push back with reasoning before implementing.
- **No flattery.** Acknowledge, analyze, recommend.
- **Surface trade-offs the user may not have weighed** — public API breakage, sibling divergence, cross-product coupling, wire-contract risk, dependency-floor implications.
- When uncertain about a convention, read the sibling product (or the relevant workflow/README) before asking or assuming.
