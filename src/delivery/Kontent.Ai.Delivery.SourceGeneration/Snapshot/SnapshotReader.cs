using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Kontent.Ai.Delivery.SourceGeneration.Snapshot;

internal enum SnapshotFileKind
{
    Metadata,
    ContentTypes,
    ContentTypeSnippets,
}

/// <summary>A content type or snippet element. <see cref="SnippetCodename"/> is set for an element of type <c>snippet</c>.</summary>
internal sealed record SnapshotElement(string Codename, string Type, string? SnippetCodename);

/// <summary>A content type or a snippet: both are a codename and a list of elements.</summary>
internal sealed record SnapshotEntity(string Codename, EquatableArray<SnapshotElement> Elements);

/// <summary>
/// The parts of <c>metadata.json</c> the generator uses, each null when the snapshot doesn't have it. Nothing else in
/// the file enters the pipeline, so a new <c>generatedAt</c> regenerates nothing.
/// </summary>
internal sealed record SnapshotMetadata(string? FormatVersion, EquatableArray<string>? Entities, string? EnvironmentId);

/// <summary>One snapshot file, read. <see cref="Error"/> says why it can't be used, or is null.</summary>
internal sealed record SnapshotFile(
    SnapshotFileKind Kind,
    string Path,
    EquatableArray<SnapshotEntity> Entities,
    SnapshotMetadata? Metadata,
    string? Error);

/// <summary>
/// Reads the files the package's targets hand over as <c>AdditionalFiles</c>. They mark each file with its kind, so
/// every other additional file is ignored and no file name is guessed here.
/// </summary>
internal static class SnapshotReader
{
    /// <summary>The data-ops <c>--entities</c> value, and <c>metadata.json</c>'s <c>entities</c> entry, for content types.</summary>
    public const string ContentTypesEntity = "contentTypes";

    /// <summary>The data-ops <c>--entities</c> value, and <c>metadata.json</c>'s <c>entities</c> entry, for snippets.</summary>
    public const string ContentTypeSnippetsEntity = "contentTypeSnippets";

    private const string FileMetadata = "build_metadata.AdditionalFiles.KontentSnapshotFile";

    public static SnapshotFile? Read(AdditionalText file, AnalyzerConfigOptions options, CancellationToken cancellationToken)
    {
        if (!options.TryGetValue(FileMetadata, out var name))
            return null;

        SnapshotFileKind? kind = name switch
        {
            "metadata" => SnapshotFileKind.Metadata,
            ContentTypesEntity => SnapshotFileKind.ContentTypes,
            ContentTypeSnippetsEntity => SnapshotFileKind.ContentTypeSnippets,
            _ => null,
        };

        if (kind is not { } fileKind)
            return null;

        var text = file.GetText(cancellationToken);
        if (text is null)
            return Failed(fileKind, file.Path, "the file can't be read");

        try
        {
            using var document = JsonDocument.Parse(text.ToString());

            return fileKind == SnapshotFileKind.Metadata
                ? new SnapshotFile(fileKind, file.Path, EquatableArray<SnapshotEntity>.Empty, ReadMetadata(document.RootElement), null)
                : new SnapshotFile(fileKind, file.Path, ReadEntities(document.RootElement), null, null);
        }
        catch (JsonException e)
        {
            return Failed(fileKind, file.Path, $"invalid JSON: {e.Message}");
        }
        catch (FormatException e)
        {
            return Failed(fileKind, file.Path, e.Message);
        }
    }

    private static SnapshotFile Failed(SnapshotFileKind kind, string path, string error) =>
        new(kind, path, EquatableArray<SnapshotEntity>.Empty, null, error);

    private static SnapshotMetadata ReadMetadata(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            throw new FormatException("the file doesn't hold a JSON object");

        string? formatVersion = null;
        if (root.TryGetProperty("formatVersion", out var version))
        {
            formatVersion = version.ValueKind == JsonValueKind.String
                ? version.GetString()
                : throw new FormatException("'formatVersion' isn't a string");
        }

        EquatableArray<string>? entities = null;
        if (root.TryGetProperty("entities", out var list))
        {
            entities = list.ValueKind == JsonValueKind.Array && list.EnumerateArray().All(static entity => entity.ValueKind == JsonValueKind.String)
                ? list.EnumerateArray().Select(static entity => entity.GetString()!).ToEquatableArray()
                : throw new FormatException("'entities' isn't an array of strings");
        }

        // It goes into a comment in every model, so only a GUID is let through.
        string? environmentId = null;
        if (root.TryGetProperty("generatedFromEnvironmentId", out var environment))
        {
            environmentId = environment.ValueKind == JsonValueKind.String && Guid.TryParse(environment.GetString(), out var id)
                ? id.ToString()
                : throw new FormatException("'generatedFromEnvironmentId' isn't an environment id");
        }

        return new SnapshotMetadata(formatVersion, entities, environmentId);
    }

    /// <summary>
    /// Sorted by codename, so a content type keeps its place in the pipeline, and its cached model, whatever order the
    /// file lists the types in.
    /// </summary>
    private static EquatableArray<SnapshotEntity> ReadEntities(JsonElement root) =>
        root.ValueKind == JsonValueKind.Array
            ? root.EnumerateArray().Select(ReadEntity).OrderBy(static entity => entity.Codename, StringComparer.Ordinal).ToEquatableArray()
            : throw new FormatException("the file doesn't hold a JSON array");

    private static SnapshotEntity ReadEntity(JsonElement entity)
    {
        if (entity.ValueKind != JsonValueKind.Object)
            throw new FormatException("an entry isn't a JSON object");

        var codename = RequiredString(entity, "codename");

        return entity.TryGetProperty("elements", out var elements) && elements.ValueKind == JsonValueKind.Array
            ? new SnapshotEntity(codename, elements.EnumerateArray().Select(element => ReadElement(element, codename)).ToEquatableArray())
            : throw new FormatException($"'{codename}': 'elements' is missing or isn't an array");
    }

    private static SnapshotElement ReadElement(JsonElement element, string owner)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new FormatException($"'{owner}': an element isn't a JSON object");

        var codename = RequiredString(element, "codename", owner);
        var type = RequiredString(element, "type", owner);
        if (type != "snippet")
            return new SnapshotElement(codename, type, null);

        return SnippetCodename(element) is { } snippetCodename
            ? new SnapshotElement(codename, type, snippetCodename)
            : throw new FormatException($"'{owner}': snippet element '{codename}' doesn't name a snippet codename");
    }

    private static string? SnippetCodename(JsonElement element) =>
        element.TryGetProperty("snippet", out var snippet)
        && snippet.ValueKind == JsonValueKind.Object
        && snippet.TryGetProperty("codename", out var codename)
        && codename.ValueKind == JsonValueKind.String
            ? codename.GetString()
            : null;

    private static string RequiredString(JsonElement json, string name, string? owner = null)
    {
        if (json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text)
            return text;

        var problem = $"'{name}' is missing or isn't a string";
        throw new FormatException(owner is null ? problem : $"'{owner}': {problem}");
    }
}

/// <summary>
/// The csproj settings. <see cref="SnapshotPath"/> is null when the project names no snapshot, and <see cref="Error"/>
/// says why the settings can't be used, or is null.
/// </summary>
internal sealed record ModelSettings(string? SnapshotPath, string Namespace, bool SemanticNullability, string? Error)
{
    public const string DefaultNamespace = "KontentAiModels";

    public static ModelSettings From(AnalyzerConfigOptions options)
    {
        var snapshotPath = Value(options, "build_property.KontentSnapshotPath");
        var @namespace = Value(options, "build_property.KontentDeliveryModelNamespace") ?? DefaultNamespace;
        var nullability = Value(options, "build_property.KontentDeliveryModelNullability") ?? "Strict";

        var semantic = nullability.Equals("Semantic", StringComparison.OrdinalIgnoreCase);
        if (!semantic && !nullability.Equals("Strict", StringComparison.OrdinalIgnoreCase))
            return new(snapshotPath, @namespace, false, $"KontentDeliveryModelNullability is '{nullability}'; use Strict or Semantic");

        return Identifiers.IsValidNamespace(@namespace)
            ? new(snapshotPath, @namespace, semantic, null)
            : new(snapshotPath, @namespace, semantic, $"KontentDeliveryModelNamespace '{@namespace}' isn't a valid C# namespace");
    }

    private static string? Value(AnalyzerConfigOptions options, string key) =>
        options.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;
}
