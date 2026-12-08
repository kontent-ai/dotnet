using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Kontent.Ai.Delivery.SourceGeneration.ContentModel;

internal enum ContentModelFileKind
{
    Manifest,
    Type,
    Snippet,
}

/// <summary>A content type or snippet element. <see cref="SnippetId"/> is set for an element of type <c>snippet</c>.</summary>
internal sealed record ContentModelElement(string Codename, string Type, string? SnippetId);

/// <summary>A content type or a snippet: both are a codename and a list of elements.</summary>
internal sealed record ContentModelEntity(string Id, string Codename, EquatableArray<ContentModelElement> Elements);

internal sealed record ContentModelManifest(string FormatVersion, EquatableArray<string> Kinds);

/// <summary>One content model file, read. Exactly one of <see cref="Entity"/>, <see cref="Manifest"/> and <see cref="Error"/> is set.</summary>
internal sealed record ContentModelFile(ContentModelFileKind Kind, string Path, ContentModelEntity? Entity, ContentModelManifest? Manifest, string? Error);

/// <summary>
/// Reads the files the package's targets hand over as <c>AdditionalFiles</c>. They mark each file with the
/// kind folder it came from, so every other additional file is ignored and no folder name is guessed here.
/// </summary>
internal static class ContentModelReader
{
    private const string KindMetadata = "build_metadata.AdditionalFiles.KontentModelKind";

    public static ContentModelFile? Read(AdditionalText file, AnalyzerConfigOptions options, CancellationToken cancellationToken)
    {
        if (!options.TryGetValue(KindMetadata, out var kindName))
            return null;

        ContentModelFileKind? kind = kindName switch
        {
            "manifest" => ContentModelFileKind.Manifest,
            "types" => ContentModelFileKind.Type,
            "snippets" => ContentModelFileKind.Snippet,
            _ => null,
        };

        if (kind is not { } fileKind)
            return null;

        var text = file.GetText(cancellationToken);
        if (text is null)
            return new ContentModelFile(fileKind, file.Path, null, null, "the file is missing or can't be read");

        try
        {
            using var document = JsonDocument.Parse(text.ToString());
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new FormatException("the file doesn't hold a JSON object");

            return fileKind == ContentModelFileKind.Manifest
                ? new ContentModelFile(fileKind, file.Path, null, ReadManifest(root), null)
                : new ContentModelFile(fileKind, file.Path, ReadEntity(root), null, null);
        }
        catch (JsonException e)
        {
            return new ContentModelFile(fileKind, file.Path, null, null, $"invalid JSON: {e.Message}");
        }
        catch (FormatException e)
        {
            return new ContentModelFile(fileKind, file.Path, null, null, e.Message);
        }
    }

    private static ContentModelManifest ReadManifest(JsonElement root) => new(
        RequiredString(root, "format_version"),
        (root.TryGetProperty("kinds", out var kinds) && kinds.ValueKind == JsonValueKind.Array
            ? kinds.EnumerateArray().Where(static kind => kind.ValueKind == JsonValueKind.String).Select(static kind => kind.GetString()!)
            : throw new FormatException("'kinds' is missing or isn't an array")).ToEquatableArray());

    private static ContentModelEntity ReadEntity(JsonElement root)
    {
        if (!root.TryGetProperty("elements", out var elements) || elements.ValueKind != JsonValueKind.Array)
            throw new FormatException("'elements' is missing or isn't an array");

        return new ContentModelEntity(
            RequiredString(root, "id"),
            RequiredString(root, "codename"),
            elements.EnumerateArray().Select(ReadElement).ToEquatableArray());
    }

    private static ContentModelElement ReadElement(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new FormatException("an element isn't a JSON object");

        var type = RequiredString(element, "type");
        var snippetId = type == "snippet"
            && element.TryGetProperty("snippet", out var snippet)
            && snippet.ValueKind == JsonValueKind.Object
            && snippet.TryGetProperty("id", out var id)
            && id.ValueKind == JsonValueKind.String
                ? id.GetString()
                : null;

        return new ContentModelElement(RequiredString(element, "codename"), type, snippetId);
    }

    private static string RequiredString(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
            ? text
            : throw new FormatException($"'{name}' is missing or isn't a string");
}

/// <summary>The csproj settings for generated models. <see cref="Error"/> says why they can't be used, or is null.</summary>
internal sealed record ModelSettings(string Namespace, bool SemanticNullability, string? Error)
{
    public const string DefaultNamespace = "KontentAiModels";

    public static ModelSettings From(AnalyzerConfigOptions options)
    {
        var @namespace = Value(options, "build_property.KontentDeliveryModelNamespace") ?? DefaultNamespace;
        var nullability = Value(options, "build_property.KontentDeliveryModelNullability") ?? "Strict";

        var semantic = nullability.Equals("Semantic", StringComparison.OrdinalIgnoreCase);
        if (!semantic && !nullability.Equals("Strict", StringComparison.OrdinalIgnoreCase))
            return new(@namespace, false, $"KontentDeliveryModelNullability is '{nullability}'; use Strict or Semantic");

        return Identifiers.IsValidNamespace(@namespace)
            ? new(@namespace, semantic, null)
            : new(@namespace, semantic, $"KontentDeliveryModelNamespace '{@namespace}' isn't a valid C# namespace");
    }

    private static string? Value(AnalyzerConfigOptions options, string key) =>
        options.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;
}
