using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Kontent.Ai.Delivery.SourceGeneration.Snapshot;

/// <summary>Whether models are generated: the project names a content model snapshot and it can be used.</summary>
internal sealed record SnapshotStatus(bool IsActive, ModelDiagnosticInfo? Error);

/// <summary>A model to emit. <see cref="ClassOwner"/> is the codename that won its class name, which another content type can sanitize to as well.</summary>
internal sealed record ModelOutput(ModelSpec Model, bool IsActive, string? ClassOwner, string? EnvironmentId)
{
    public bool IsEmitted => IsActive && Model.ClassName is not null && ClassOwner == Model.Codename;
}

/// <summary>A generated model, as the type provider needs to list it.</summary>
internal sealed record GeneratedModelEntry(string Codename, string FullyQualifiedName, string ClassName, string FilePath);

/// <summary>
/// Generates a model per content type in the project's content model snapshot, and hands the type provider the
/// list of what it generated. Without a snapshot it produces nothing.
/// </summary>
/// <remarks>
/// Every step carries plain records, so the driver can tell an unchanged step from a changed one. Typing in a C#
/// file changes none of these inputs, so no JSON is read and no model is rewritten. A changed content type rewrites
/// only its model, a changed snippet only the models whose output it changes, and a new <c>generatedAt</c> nothing.
/// </remarks>
internal static class SnapshotPipeline
{
    public const string FilesStep = "SnapshotFiles";
    public const string ModelsStep = "Models";
    public const string OutputsStep = "ModelOutputs";

    private const string SupportedMajorVersion = "1";
    private const string SnapshotCommand = "data-ops sync snapshot --entities contentTypes contentTypeSnippets";

    private static readonly SnapshotStatus Inactive = new(false, null);
    private static readonly SnapshotStatus Active = new(true, null);

    public static IncrementalValueProvider<EquatableArray<GeneratedModelEntry>> Register(IncrementalGeneratorInitializationContext context)
    {
        var files = context.AdditionalTextsProvider
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Select(static (pair, ct) => SnapshotReader.Read(pair.Left, pair.Right.GetOptions(pair.Left), ct))
            .WithTrackingName(FilesStep)
            .Where(static file => file is not null)
            .Select(static (file, _) => file!);

        var settings = context.AnalyzerConfigOptionsProvider
            .Select(static (options, _) => ModelSettings.From(options.GlobalOptions));

        var status = files.Collect()
            .Combine(settings)
            .Select(static (input, _) => Check(input.Left, input.Right));

        var snippets = files
            .Where(static file => file.Kind == SnapshotFileKind.ContentTypeSnippets)
            .SelectMany(static (file, _) => file.Entities.Items)
            .Collect()
            .Select(static (all, _) => all.ToEquatableArray());

        // One item per content type, so the models below are cached per type although one file holds them all.
        var contentTypes = files
            .Where(static file => file.Kind == SnapshotFileKind.ContentTypes)
            .SelectMany(static (file, _) => file.Entities.Items.Select(entity => (Entity: entity, file.Path)));

        var models = contentTypes
            .Combine(snippets)
            .Combine(settings)
            .Select(static (input, _) => ModelBuilder.Build(input.Left.Left.Entity, input.Left.Left.Path, input.Left.Right, input.Right))
            .WithTrackingName(ModelsStep);

        var classOwners = models.Collect().Select(static (all, _) => ClaimClassNames(all));

        var environmentId = files
            .Where(static file => file.Kind == SnapshotFileKind.Metadata)
            .Select(static (file, _) => file.Metadata?.EnvironmentId)
            .Collect()
            .Select(static (ids, _) => ids.FirstOrDefault());

        var outputs = models
            .Combine(classOwners)
            .Combine(status)
            .Combine(environmentId)
            .Select(static (input, _) =>
            {
                var (((model, owners), snapshot), environment) = input;
                return new ModelOutput(model, snapshot.IsActive, OwnerOf(owners, model.ClassName), environment);
            })
            .WithTrackingName(OutputsStep);

        context.RegisterSourceOutput(status, static (spc, snapshot) =>
        {
            if (snapshot.Error is { } error)
                spc.ReportDiagnostic(ToDiagnostic(error));
        });

        context.RegisterSourceOutput(outputs, static (spc, output) => Emit(spc, output));

        return outputs
            .Where(static output => output.IsEmitted)
            .Select(static (output, _) => new GeneratedModelEntry(
                output.Model.Codename, output.Model.FullyQualifiedName, output.Model.ClassName!, output.Model.FilePath))
            .Collect()
            .Select(static (all, _) => all.ToEquatableArray());
    }

    private static SnapshotStatus Check(ImmutableArray<SnapshotFile> files, ModelSettings settings)
    {
        if (settings.SnapshotPath is not { } path)
            return Inactive;

        if (settings.Error is { } settingsError)
            return Unusable(string.Empty, settingsError);

        var unreadable = files.Where(static file => file.Error is not null).OrderBy(static file => file.Path, StringComparer.Ordinal).FirstOrDefault();
        if (unreadable is not null)
            return Unusable(unreadable.Path, $"{unreadable.Path}: {unreadable.Error}");

        var metadataFile = files.FirstOrDefault(static file => file.Kind == SnapshotFileKind.Metadata);
        if (metadataFile?.Metadata is not { } metadata)
            return Unusable(string.Empty, $"KontentSnapshotPath '{path}' has no metadata.json. It must point at a folder made by 'data-ops sync snapshot'");

        if (metadata.FormatVersion is { } version && version.Split('.')[0] != SupportedMajorVersion)
        {
            return Unusable(metadataFile.Path,
                $"{metadataFile.Path}: formatVersion {version} isn't supported. This version reads format {SupportedMajorVersion}.x; update Kontent.Ai.Delivery.SourceGeneration");
        }

        if (!Holds(files, metadata, SnapshotFileKind.ContentTypes, SnapshotReader.ContentTypesEntity))
        {
            return Unusable(metadataFile.Path,
                $"the snapshot doesn't contain contentTypes.json. Take it with '{SnapshotCommand}'");
        }

        // The list says the run wrote the file, so a missing one means the folder was changed by hand or the run didn't
        // finish. That fails even when no content type uses a snippet.
        if (metadata.Entities is { } listed && listed.Contains(SnapshotReader.ContentTypeSnippetsEntity)
            && !files.Any(static file => file.Kind == SnapshotFileKind.ContentTypeSnippets))
        {
            return Unusable(metadataFile.Path,
                $"metadata.json lists {SnapshotReader.ContentTypeSnippetsEntity}, but the snapshot doesn't contain contentTypeSnippets.json. Take it again with '{SnapshotCommand}'");
        }

        var typesFile = files.First(static file => file.Kind == SnapshotFileKind.ContentTypes);
        var snippetUses = typesFile.Entities
            .SelectMany(static type => type.Elements
                .Where(static element => element.Type == "snippet")
                .Select(element => (Type: type.Codename, Snippet: element.SnippetCodename!)))
            .ToList();

        if (snippetUses.Count == 0)
            return Active;

        if (!Holds(files, metadata, SnapshotFileKind.ContentTypeSnippets, SnapshotReader.ContentTypeSnippetsEntity))
        {
            return Unusable(metadataFile.Path,
                $"content type '{snippetUses[0].Type}' uses a snippet, but the snapshot doesn't contain contentTypeSnippets.json. Take it with '{SnapshotCommand}'");
        }

        // data-ops refuses to write a type whose snippet doesn't exist, so a miss means the two files come from
        // different runs. Generating anyway would leave the snippet's properties out of the model without a failure.
        var snippetCodenames = files
            .Where(static file => file.Kind == SnapshotFileKind.ContentTypeSnippets)
            .SelectMany(static file => file.Entities)
            .Select(static snippet => snippet.Codename)
            .ToImmutableHashSet(StringComparer.Ordinal);

        var missing = snippetUses.FirstOrDefault(use => !snippetCodenames.Contains(use.Snippet));
        return missing.Type is null
            ? Active
            : Unusable(typesFile.Path,
                $"content type '{missing.Type}' uses snippet '{missing.Snippet}', which contentTypeSnippets.json doesn't contain, so the two files come from different snapshots. Take both again with '{SnapshotCommand}'");
    }

    /// <summary>
    /// Whether the snapshot holds a kind. Without an <c>entities</c> list in <c>metadata.json</c> the file is the only
    /// sign; with one, the list decides too, so a file left over from an earlier snapshot doesn't count.
    /// </summary>
    private static bool Holds(ImmutableArray<SnapshotFile> files, SnapshotMetadata metadata, SnapshotFileKind kind, string entity) =>
        files.Any(file => file.Kind == kind)
        && (metadata.Entities is not { } entities || entities.Contains(entity));

    private static SnapshotStatus Unusable(string path, string message) =>
        new(false, new ModelDiagnosticInfo(ModelDiagnostic.Unusable, path, message));

    /// <summary>
    /// Two content types whose codenames sanitize to one class name would both define it. The first codename in
    /// ordinal order keeps it, so the outcome doesn't depend on the order the snapshot lists the types in.
    /// </summary>
    private static EquatableArray<ClassClaim> ClaimClassNames(ImmutableArray<ModelSpec> models) =>
        models
            .Where(static model => model.ClassName is not null)
            .GroupBy(static model => model.ClassName!, StringComparer.Ordinal)
            .Select(static group => new ClassClaim(group.Key, group.Select(static m => m.Codename).OrderBy(static c => c, StringComparer.Ordinal).First()))
            .OrderBy(static claim => claim.ClassName, StringComparer.Ordinal)
            .ToEquatableArray();

    private static string? OwnerOf(EquatableArray<ClassClaim> claims, string? className) =>
        claims.FirstOrDefault(claim => claim.ClassName == className)?.Codename;

    private static void Emit(SourceProductionContext context, ModelOutput output)
    {
        if (!output.IsActive)
            return;

        var model = output.Model;
        foreach (var diagnostic in model.Diagnostics)
        {
            context.ReportDiagnostic(ToDiagnostic(diagnostic));
        }

        if (model.ClassName is null)
            return;

        if (!output.IsEmitted)
        {
            context.ReportDiagnostic(ToDiagnostic(new ModelDiagnosticInfo(ModelDiagnostic.ContentTypeSkipped, model.FilePath,
                $"Skipping content type '{model.Codename}': it generates the same model as '{output.ClassOwner}' ('{model.ClassName}'). Rename one of them in Kontent.ai.")));
            return;
        }

        context.AddSource(ModelWriter.HintName(model), ContentTypeGenerator.ToSourceText(ModelWriter.Write(model, output.EnvironmentId)));
    }

    private static Diagnostic ToDiagnostic(ModelDiagnosticInfo info)
    {
        var descriptor = info.Kind switch
        {
            ModelDiagnostic.ElementSkipped => DiagnosticDescriptors.ElementSkipped,
            ModelDiagnostic.ContentTypeSkipped => DiagnosticDescriptors.ContentTypeSkipped,
            _ => DiagnosticDescriptors.SnapshotUnusable,
        };

        var location = info.FilePath.Length == 0
            ? Location.None
            : Location.Create(info.FilePath, default, default);

        return Diagnostic.Create(descriptor, location, info.Message);
    }

    internal sealed record ClassClaim(string ClassName, string Codename);
}
