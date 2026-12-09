using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Kontent.Ai.Delivery.SourceGeneration.Tests;

public class SnapshotGenerationTests
{
    private const string SnapshotFileMetadata = "build_metadata.AdditionalFiles.KontentSnapshotFile";
    private const string ArticleModel = "KontentModels.Article.g.cs";
    private const string MetadataPath = "snapshot/metadata.json";
    private const string TypesPath = "snapshot/contentTypes.json";
    private const string SnippetsPath = "snapshot/contentTypeSnippets.json";

    // What data-ops 2.8 writes: no formatVersion and no entities list yet.
    private const string DataOpsMetadata = """
        {
          "generatedAt": "2026-12-09T10:00:00.000Z",
          "generatedWithVersion": "2.8.3",
          "generatedFromEnvironmentId": "00000000-0000-0000-0000-000000000001"
        }
        """;

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    private static readonly string SampleArticle = ContentType("article", Element("title", "text"), Element("rating", "custom"));
    private static readonly string SampleAuthor = ContentType("author", Element("name", "text"));
    private static readonly string SamplePage = ContentType("page", Element("headline", "text"), SnippetReference("metadata", "metadata"));
    private static readonly string SampleSnippet = Snippet("metadata", Element("metadata__title", "text"));

    [Fact]
    public void Snapshot_GeneratesAModelPerContentType_AndTheTypeProviderListsIt()
    {
        var run = RunGenerator(Snapshot(types: [ContentType("article", Element("title", "text"), Element("body_copy", "rich_text"), Element("hero", "asset"))]));

        run.Diagnostics.Should().BeEmpty();
        run.Source(ArticleModel).Should()
            .Contain("namespace KontentAiModels;")
            .And.Contain("[global::Kontent.Ai.Delivery.Attributes.ContentTypeCodename(\"article\")]")
            .And.Contain("public partial record Article")
            .And.Contain("public const string BodyCopyCodename = \"body_copy\";")
            .And.Contain("public const string ContentTypeCodename = \"article\";")
            .And.Contain("[global::System.Text.Json.Serialization.JsonPropertyName(\"body_copy\")]")
            .And.Contain("public global::Kontent.Ai.Delivery.ContentItems.RichText.RichTextContent? BodyCopy { get; init; }")
            .And.Contain("public global::System.Collections.Generic.IEnumerable<global::Kontent.Ai.Delivery.ContentItems.Asset>? Hero { get; init; }");
        run.Provider.Should().Contain("{ \"article\", typeof(global::KontentAiModels.Article) }");
    }

    [Fact]
    public void Snapshot_InlinesSnippetElementsByCodename_AndDropsGuidelines()
    {
        var run = RunGenerator(Snapshot(
            types: [ContentType("page", Element("headline", "text"), Element("tips", "guidelines"), SnippetReference("metadata", "metadata"))],
            snippets: [Snippet("metadata", Element("metadata__title", "text"), Element("metadata__tips", "guidelines"))]));

        run.Diagnostics.Should().BeEmpty();
        var model = run.Source("KontentModels.Page.g.cs");
        model.Should().Contain("[global::System.Text.Json.Serialization.JsonPropertyName(\"metadata__title\")]")
            .And.Contain("string? MetadataTitle { get; init; }")
            .And.Contain("string? Headline { get; init; }")
            .And.NotContain("Tips");
    }

    [Fact]
    public void Snapshot_SnippetMissingFromItsFile_IsAnError_AndGeneratesNothing()
    {
        // data-ops won't write such a snapshot, so the two files come from different runs.
        var run = RunGenerator(Snapshot(
            types: [ContentType("article", Element("title", "text")), SamplePage],
            snippets: [Snippet("seo", Element("seo__title", "text"))]));

        var error = run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG005").Which;
        error.GetMessage().Should().Contain("content type 'page' uses snippet 'metadata', which contentTypeSnippets.json doesn't contain")
            .And.Contain("different snapshots");
        error.Location.GetLineSpan().Path.Should().Be(TypesPath);
        run.HintNames.Should().NotContain(ArticleModel);
    }

    [Fact]
    public void Snapshot_SubpagesElement_IsALinkedItemsProperty_AsTheDeliveryApiReportsIt()
    {
        var run = RunGenerator(Snapshot(types: [ContentType("page", Element("children", "subpages"))]));

        run.Source("KontentModels.Page.g.cs").Should()
            .Contain("public global::System.Collections.Generic.IEnumerable<global::Kontent.Ai.Delivery.Abstractions.IEmbeddedContent>? Children { get; init; }");
    }

    [Fact]
    public void Snapshot_UnknownElementType_IsSkippedWithAWarningOnTheContentTypesFile()
    {
        var run = RunGenerator(Snapshot(types: [ContentType("article", Element("title", "text"), Element("rating", "star_rating"))]));

        var warning = run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG006").Which;
        warning.Severity.Should().Be(DiagnosticSeverity.Warning);
        warning.GetMessage().Should().Contain("'star_rating'").And.Contain("'rating'");
        warning.Location.GetLineSpan().Path.Should().Be(TypesPath);
        run.Source(ArticleModel).Should().Contain("Title { get; init; }").And.NotContain("Rating");
    }

    [Fact]
    public void Snapshot_ElementNamedLikeItsContentType_IsSkipped_SoTheModelCompiles()
    {
        // A member may not share its record's name (CS0542).
        var run = RunGenerator(Snapshot(types: [ContentType("title", Element("title", "text"), Element("subtitle", "text"))]));

        run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG006")
            .Which.GetMessage().Should().Contain("the name of the record itself");
        run.Source("KontentModels.Title.g.cs").Should().Contain("Subtitle { get; init; }");
    }

    [Fact]
    public void Snapshot_ElementsProducingOneIdentifier_KeepTheFirst()
    {
        var run = RunGenerator(Snapshot(types: [ContentType("article", Element("my_element", "text"), Element("my__element", "number"))]));

        run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG006")
            .Which.GetMessage().Should().Contain("'my__element' and 'my_element' both produce the identifier 'MyElement'");
        run.Source(ArticleModel).Should().Contain("string? MyElement { get; init; }").And.NotContain("double?");
    }

    [Fact]
    public void Snapshot_ContentTypesProducingOneClassName_TheFirstCodenameInOrdinalOrderKeepsIt()
    {
        var run = RunGenerator(Snapshot(types: [ContentType("my_type", Element("a", "text")), ContentType("my__type", Element("b", "text"))]));

        run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG007")
            .Which.GetMessage().Should().Contain("'my_type'").And.Contain("'my__type'");
        run.Source("KontentModels.MyType.g.cs").Should().Contain("ContentTypeCodename(\"my__type\")");
        run.Provider.Should().NotContain("\"my_type\"");
    }

    [Fact]
    public void Snapshot_AndADeclaredModelForOneContentType_IsADuplicateCodename()
    {
        var declared = """
            using Kontent.Ai.Delivery.Attributes;

            namespace App.Handwritten;

            [ContentTypeCodename("article")]
            public partial record Article;
            """;

        var run = RunGenerator(Snapshot(types: [ContentType("article", Element("title", "text"))]), declared);

        run.Diagnostics.Where(d => d.Id == "KDSG001").Should().HaveCount(2)
            .And.AllSatisfy(d => d.GetMessage().Should().Contain("Article, Article (snapshot contentTypes.json)"));
        run.Provider.Should().NotContain("\"article\"");
    }

    [Fact]
    public void Snapshot_AndDeclaredModelsForDifferentContentTypes_ShareOneTypeProvider()
    {
        var declared = """
            using Kontent.Ai.Delivery.Attributes;

            namespace App.Handwritten;

            [ContentTypeCodename("author")]
            public sealed class Author;
            """;

        var run = RunGenerator(Snapshot(types: [ContentType("article", Element("title", "text"))]), declared);

        run.Diagnostics.Should().BeEmpty();
        run.Provider.Should()
            .Contain("{ \"article\", typeof(global::KontentAiModels.Article) }")
            .And.Contain("{ \"author\", typeof(global::App.Handwritten.Author) }");
    }

    [Fact]
    public void Snapshot_ProjectSettings_SetTheNamespaceAndNullability()
    {
        var run = RunGenerator(
            Snapshot(types: [ContentType("article", Element("title", "text"), Element("tags", "taxonomy"), Element("rank", "number"))]),
            settings: new Dictionary<string, string>
            {
                ["build_property.KontentDeliveryModelNamespace"] = "MyApp.Models",
                ["build_property.KontentDeliveryModelNullability"] = "Semantic",
            });

        run.Diagnostics.Should().BeEmpty();
        run.Source(ArticleModel).Should()
            .Contain("namespace MyApp.Models;")
            .And.Contain("public string Title { get; init; } = string.Empty;")
            .And.Contain("public global::System.Collections.Generic.IEnumerable<global::Kontent.Ai.Delivery.SharedModels.TaxonomyTerm> Tags { get; init; } = [];")
            .And.Contain("public double? Rank { get; init; }")
            .And.NotContain("Rank { get; init; } =");
        run.Provider.Should().Contain("typeof(global::MyApp.Models.Article)");
    }

    [Theory]
    [InlineData("build_property.KontentDeliveryModelNamespace", "My App", "isn't a valid C# namespace")]
    [InlineData("build_property.KontentDeliveryModelNamespace", "App.class", "isn't a valid C# namespace")]
    [InlineData("build_property.KontentDeliveryModelNullability", "Loose", "use Strict or Semantic")]
    public void Snapshot_InvalidProjectSetting_IsAnError_AndGeneratesNothing(string key, string value, string message)
    {
        var run = RunGenerator(
            Snapshot(types: [ContentType("article", Element("title", "text"))]),
            settings: new Dictionary<string, string> { [key] = value });

        run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG005")
            .Which.GetMessage().Should().Contain(message);
        run.HintNames.Should().NotContain(ArticleModel);
    }

    [Theory]
    [InlineData("""{ "generatedAt": "2026-12-09T10:00:00.000Z" }""")]
    [InlineData("""{ "formatVersion": "1.0" }""")]
    [InlineData("""{ "formatVersion": "1.3", "entities": ["contentTypes", "taxonomies"] }""")]
    public void Snapshot_ReadableMetadata_GeneratesModels(string metadata)
    {
        var run = RunGenerator(Snapshot(types: [ContentType("article", Element("title", "text"))], metadata: metadata));

        run.Diagnostics.Should().BeEmpty();
        run.HintNames.Should().Contain(ArticleModel);
    }

    [Theory]
    [InlineData("""{ "formatVersion": "2.0" }""", "formatVersion 2.0 isn't supported")]
    [InlineData("""{ "formatVersion": 1 }""", "'formatVersion' isn't a string")]
    [InlineData("""{ "entities": "contentTypes" }""", "'entities' isn't an array of strings")]
    [InlineData("""{ "generatedFromEnvironmentId": 1 }""", "'generatedFromEnvironmentId' isn't an environment id")]
    [InlineData("""{ "generatedFromEnvironmentId": "1\nnamespace Injected;" }""", "'generatedFromEnvironmentId' isn't an environment id")]
    [InlineData("""[]""", "doesn't hold a JSON object")]
    [InlineData("""{ "generatedAt": """, "invalid JSON")]
    public void Snapshot_UnusableMetadata_IsAnError_AndGeneratesNothing(string metadata, string message)
    {
        var run = RunGenerator(Snapshot(types: [ContentType("article", Element("title", "text"))], metadata: metadata));

        var error = run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG005").Which;
        error.Severity.Should().Be(DiagnosticSeverity.Error);
        error.GetMessage().Should().Contain(message);
        error.Location.GetLineSpan().Path.Should().Be(MetadataPath);
        run.HintNames.Should().NotContain(ArticleModel).And.NotContain("GeneratedTypeProvider.g.cs");
    }

    [Fact]
    public void Snapshot_PathWithoutMetadata_SaysWhatTheFolderMustBe()
    {
        // The package's targets leave out files that don't exist, so a wrong path arrives as no files at all.
        var run = RunGenerator([]);

        run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG005")
            .Which.GetMessage().Should().Contain("KontentSnapshotPath 'snapshot' has no metadata.json").And.Contain("'data-ops sync snapshot'");
    }

    [Fact]
    public void Snapshot_WithoutContentTypes_IsAnError_NamingTheFileAndTheEntitiesToTake()
    {
        var run = RunGenerator(Snapshot());

        var error = run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG005").Which;
        error.GetMessage().Should().Contain("doesn't contain contentTypes.json")
            .And.Contain("'data-ops sync snapshot --entities contentTypes contentTypeSnippets'");
        error.Location.GetLineSpan().Path.Should().Be(MetadataPath);
    }

    [Fact]
    public void Snapshot_WithoutSnippets_IsAnError_WhenAContentTypeUsesOne()
    {
        var run = RunGenerator(Snapshot(types: [ContentType("article", Element("title", "text")), SamplePage]));

        run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG005")
            .Which.GetMessage().Should().Contain("content type 'page' uses a snippet")
            .And.Contain("doesn't contain contentTypeSnippets.json")
            .And.Contain("--entities contentTypes contentTypeSnippets");
        run.HintNames.Should().NotContain(ArticleModel);
    }

    [Fact]
    public void Snapshot_WithoutSnippets_GeneratesModels_WhenNoContentTypeUsesOne()
    {
        var run = RunGenerator(Snapshot(types: [ContentType("article", Element("title", "text"))]));

        run.Diagnostics.Should().BeEmpty();
        run.HintNames.Should().Contain(ArticleModel);
    }

    [Fact]
    public void Snapshot_EntitiesListNamingSnippets_WithoutTheirFile_IsAnError_EvenWhenNoContentTypeUsesOne()
    {
        var run = RunGenerator(Snapshot(
            types: [ContentType("article", Element("title", "text"))],
            metadata: """{ "formatVersion": "1.0", "entities": ["contentTypes", "contentTypeSnippets"] }"""));

        var error = run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG005").Which;
        error.GetMessage().Should().Contain("metadata.json lists contentTypeSnippets, but the snapshot doesn't contain contentTypeSnippets.json");
        error.Location.GetLineSpan().Path.Should().Be(MetadataPath);
        run.HintNames.Should().NotContain(ArticleModel);
    }

    [Fact]
    public void Snapshot_EntitiesList_LeavesOutAFileFromAnEarlierSnapshot()
    {
        var run = RunGenerator(Snapshot(
            types: [SamplePage],
            snippets: [SampleSnippet],
            metadata: """{ "formatVersion": "1.0", "entities": ["contentTypes"] }"""));

        run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG005")
            .Which.GetMessage().Should().Contain("doesn't contain contentTypeSnippets.json");
    }

    [Theory]
    [InlineData("""[{ "codename": "article", "elements": [] }, { "codename": "broken" }]""", "'broken': 'elements' is missing or isn't an array")]
    [InlineData("""[{ "codename": "article", "elements": [{ "codename": "title" }] }]""", "'article': 'type' is missing or isn't a string")]
    [InlineData("""[{ "codename": "page", "elements": [{ "codename": "metadata", "type": "snippet" }] }]""", "'page': snippet element 'metadata' doesn't name a snippet codename")]
    [InlineData("""{ "codename": "article", "elements": [] }""", "doesn't hold a JSON array")]
    [InlineData("""[{ "codename": "article", """, "invalid JSON")]
    public void Snapshot_MalformedContentTypes_IsAnErrorNamingTheFile_AndGeneratesNothing(string json, string message)
    {
        var run = RunGenerator([MetadataFile(DataOpsMetadata), new SnapshotText(TypesPath, "contentTypes", json)]);

        var error = run.Diagnostics.Should().ContainSingle(d => d.Id == "KDSG005").Which;
        error.GetMessage().Should().Contain(TypesPath).And.Contain(message);
        error.Location.GetLineSpan().Path.Should().Be(TypesPath);
        run.HintNames.Should().NotContain(ArticleModel);
    }

    [Fact]
    public void Snapshot_AcceptsWindowsLineEndings()
    {
        // Git on Windows may convert line endings on checkout.
        var files = SampleSnapshot().Select(file => file.WithContent(file.Content.Replace("\n", "\r\n")));

        var run = RunGenerator(files);

        run.Diagnostics.Should().BeEmpty();
        run.Source(ArticleModel).Should().Contain("Title { get; init; }");
    }

    [Fact]
    public void GeneratedFiles_EndLinesWithLineFeeds_OnEveryOS()
    {
        // A project can commit the generated files, and Windows and macOS builds have to write the same bytes.
        var run = RunGenerator(SampleSnapshot());

        run.HintNames.Should().Contain([ArticleModel, "GeneratedTypeProvider.g.cs", "ContentTypeCodenameAttribute.g.cs"]);
        run.Result.GeneratedSources.Should().AllSatisfy(source => source.SourceText.ToString().Should().NotContain("\r"));
    }

    [Theory]
    [InlineData(DataOpsMetadata, "00000000-0000-0000-0000-000000000001")]
    [InlineData("""{ "generatedFromEnvironmentId": "0000000A-0000-0000-0000-000000000001" }""", "0000000a-0000-0000-0000-000000000001")]
    public void Snapshot_EnvironmentId_IsInTheModelHeader(string metadata, string environmentId)
    {
        var run = RunGenerator(Snapshot(types: [ContentType("article", Element("title", "text"))], metadata: metadata));

        run.Source(ArticleModel).Should().Contain($"// Environment id: {environmentId}\n");
    }

    [Fact]
    public void Snapshot_WithoutEnvironmentId_LeavesItOutOfTheHeader()
    {
        var run = RunGenerator(Snapshot(types: [ContentType("article", Element("title", "text"))], metadata: """{ "formatVersion": "1.0" }"""));

        run.Diagnostics.Should().BeEmpty();
        run.Source(ArticleModel).Should().NotContain("Environment id");
    }

    [Fact]
    public void FieldsTheGeneratorDoesNotRead_DoNotChangeTheGeneratedCode()
    {
        // Names, custom element parameters and metadata.json's timestamps change without the Delivery shape changing.
        var snapshot = SampleSnapshot();
        var sameShape = snapshot
            .Select(file => file.WithContent(file.Content
                .Replace("\"name\": \"", "\"name\": \"Renamed ")
                .Replace("\"type\": \"custom\"", "\"type\": \"custom\", \"json_parameters\": \"{ \\\"apiKey\\\": \\\"x\\\" }\"")
                .Replace("2026-12-09T10:00:00.000Z", "2026-12-24T18:00:00.000Z")))
            .ToImmutableArray();
        sameShape.Select(file => file.Content).Should().NotIntersectWith(snapshot.Select(file => file.Content));

        var original = RunGenerator(snapshot);
        var other = RunGenerator(sameShape);

        other.Diagnostics.Should().BeEmpty();
        GeneratedCode(other).Should().Equal(GeneratedCode(original));
    }

    [Fact]
    public void WithoutSnapshot_OtherAdditionalFilesChangeNothing()
    {
        var declared = """
            using Kontent.Ai.Delivery.Attributes;

            namespace App;

            [ContentTypeCodename("article")]
            public sealed class Article;
            """;

        var withoutFiles = RunGenerator([], declared, snapshotPath: null);
        var withUnrelatedFile = RunGenerator([new SnapshotText("stylecop.json", string.Empty, "{}")], declared, snapshotPath: null);

        withUnrelatedFile.Diagnostics.Should().BeEmpty();
        withUnrelatedFile.HintNames.Should().BeEquivalentTo("ContentTypeCodenameAttribute.g.cs", "GeneratedTypeProvider.g.cs");
        withUnrelatedFile.Provider.Should().Be(withoutFiles.Provider);
    }

    [Fact]
    public void EditingCSharp_NeitherRereadsTheSnapshotNorRewritesAModel()
    {
        var run = RunGenerator(SampleSnapshot(), "namespace App; public class Service { }");

        var edited = run.Input.ReplaceSyntaxTree(
            run.Input.SyntaxTrees.Single(),
            CSharpSyntaxTree.ParseText("namespace App; public class Service { public int Count { get; set; } }", ParseOptions));
        var rerun = run.Driver.RunGenerators(edited).GetRunResult().Results.Single();

        Reasons(rerun, "SnapshotFiles").Should().NotBeEmpty().And.OnlyContain(reason => reason == IncrementalStepRunReason.Cached);
        Reasons(rerun, "Models").Should().NotBeEmpty().And.OnlyContain(reason => reason == IncrementalStepRunReason.Cached);
        Reasons(rerun, "ModelOutputs").Should().NotBeEmpty().And.OnlyContain(reason => reason == IncrementalStepRunReason.Cached);
    }

    [Fact]
    public void EditingOneContentType_RewritesOnlyThatModel()
    {
        var files = SampleSnapshot();
        var run = RunGenerator(files);

        var article = ContentType("article", Element("title", "text"), Element("rating", "custom"), Element("summary", "text"));
        var driver = run.Driver.ReplaceAdditionalText(files.Single(file => file.Path == TypesPath), TypesFile(article, SampleAuthor, SamplePage));
        var rerun = driver.RunGenerators(run.Input).GetRunResult().Results.Single();

        Reasons(rerun, "SnapshotFiles").Count(reason => reason == IncrementalStepRunReason.Modified).Should().Be(1);
        Reasons(rerun, "Models").Count(reason => reason == IncrementalStepRunReason.Modified).Should().Be(1);
        Reasons(rerun, "ModelOutputs").Count(reason => reason == IncrementalStepRunReason.Modified).Should().Be(1);
        rerun.GeneratedSources.Single(source => source.HintName == ArticleModel).SourceText.ToString().Should().Contain("Summary");
    }

    [Fact]
    public void EditingASnippet_RewritesOnlyTheModelsThatUseIt()
    {
        var files = SampleSnapshot();
        var run = RunGenerator(files);

        var snippet = Snippet("metadata", Element("metadata__title", "text"), Element("metadata__image", "asset"));
        var driver = run.Driver.ReplaceAdditionalText(files.Single(file => file.Path == SnippetsPath), SnippetsFile(snippet));
        var rerun = driver.RunGenerators(run.Input).GetRunResult().Results.Single();

        Reasons(rerun, "ModelOutputs").Count(reason => reason == IncrementalStepRunReason.Modified).Should().Be(1);
        rerun.GeneratedSources.Single(source => source.HintName == "KontentModels.Page.g.cs").SourceText.ToString().Should().Contain("MetadataImage");
    }

    [Fact]
    public void NewSnapshotTimestamp_RewritesNothing()
    {
        // The same content model gives the same models, whenever the snapshot was taken.
        var files = SampleSnapshot();
        var run = RunGenerator(files);

        var driver = run.Driver.ReplaceAdditionalText(
            files.Single(file => file.Path == MetadataPath),
            MetadataFile(DataOpsMetadata.Replace("2026-12-09T10:00:00.000Z", "2026-12-24T18:00:00.000Z")));
        var rerun = driver.RunGenerators(run.Input).GetRunResult().Results.Single();

        Reasons(rerun, "SnapshotFiles").Should().Contain(IncrementalStepRunReason.Unchanged).And.NotContain(IncrementalStepRunReason.Modified);
        Reasons(rerun, "Models").Should().NotContain(IncrementalStepRunReason.Modified);
        Reasons(rerun, "ModelOutputs").Should().NotContain(IncrementalStepRunReason.Modified);
    }

    private static ImmutableArray<SnapshotText> SampleSnapshot() =>
        Snapshot(types: [SampleArticle, SampleAuthor, SamplePage], snippets: [SampleSnippet]);

    /// <summary>A snapshot folder. A file is left out when its argument is null, as data-ops leaves out what <c>--entities</c> doesn't name.</summary>
    private static ImmutableArray<SnapshotText> Snapshot(
        string[]? types = null,
        string[]? snippets = null,
        string metadata = DataOpsMetadata)
    {
        var files = ImmutableArray.CreateBuilder<SnapshotText>();
        files.Add(MetadataFile(metadata));

        if (types is not null)
            files.Add(TypesFile(types));

        if (snippets is not null)
            files.Add(SnippetsFile(snippets));

        return files.ToImmutable();
    }

    private static SnapshotText MetadataFile(string json) => new(MetadataPath, "metadata", json);

    private static SnapshotText TypesFile(params string[] types) => new(TypesPath, "contentTypes", JsonArray(types));

    private static SnapshotText SnippetsFile(params string[] snippets) => new(SnippetsPath, "contentTypeSnippets", JsonArray(snippets));

    private static string JsonArray(IEnumerable<string> entries) => $"[\n{string.Join(",\n", entries)}\n]";

    private static string ContentType(string codename, params string[] elements) => $$"""
        {
          "name": "{{codename}}",
          "codename": "{{codename}}",
          "elements": [{{string.Join(",", elements)}}],
          "content_groups": []
        }
        """;

    private static string Snippet(string codename, params string[] elements) => $$"""
        {
          "name": "{{codename}}",
          "codename": "{{codename}}",
          "elements": [{{string.Join(",", elements)}}]
        }
        """;

    private static string Element(string codename, string type) =>
        $$"""{ "name": "{{codename}}", "guidelines": null, "type": "{{type}}", "codename": "{{codename}}" }""";

    private static string SnippetReference(string codename, string snippetCodename) =>
        $$"""{ "snippet": { "codename": "{{snippetCodename}}" }, "type": "snippet", "codename": "{{codename}}" }""";

    private static IEnumerable<(string HintName, string Text)> GeneratedCode(GeneratorRun run) =>
        run.Result.GeneratedSources
            .Select(source => (source.HintName, source.SourceText.ToString()))
            .OrderBy(source => source.HintName, StringComparer.Ordinal);

    private static IEnumerable<IncrementalStepRunReason> Reasons(GeneratorRunResult result, string step) =>
        result.TrackedSteps[step].SelectMany(run => run.Outputs).Select(output => output.Reason);

    private static GeneratorRun RunGenerator(
        IEnumerable<SnapshotText> files,
        string source = "namespace App;",
        IReadOnlyDictionary<string, string>? settings = null,
        string? snapshotPath = "snapshot")
    {
        var references = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location))
            .Select(a => a.Location)
            .Concat(
            [
                typeof(Abstractions.ITypeProvider).Assembly.Location,
                typeof(ContentItems.Asset).Assembly.Location,
                typeof(System.Text.Json.Serialization.JsonPropertyNameAttribute).Assembly.Location,
            ])
            .Distinct()
            .Select(location => MetadataReference.CreateFromFile(location));

        var input = CSharpCompilation.Create(
            assemblyName: "TestAssembly",
            syntaxTrees: [CSharpSyntaxTree.ParseText(source, ParseOptions)],
            references: references,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var globalOptions = new Dictionary<string, string>(settings ?? new Dictionary<string, string>());
        if (snapshotPath is not null)
            globalOptions["build_property.KontentSnapshotPath"] = snapshotPath;

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: [new ContentTypeGenerator().AsSourceGenerator()],
            additionalTexts: files,
            parseOptions: ParseOptions,
            optionsProvider: new TestOptionsProvider(globalOptions),
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

        driver = driver.RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);
        var result = driver.GetRunResult();

        // Whatever the generator emits must compile, warnings included: a model is code in someone else's build.
        output.GetDiagnostics()
            .Where(d => d.Severity >= DiagnosticSeverity.Warning && d.Location.SourceTree is { } tree && result.GeneratedTrees.Contains(tree))
            .Should().BeEmpty();

        return new GeneratorRun(driver, input, diagnostics, result.Results.Single());
    }

    private sealed record GeneratorRun(GeneratorDriver Driver, Compilation Input, ImmutableArray<Diagnostic> Diagnostics, GeneratorRunResult Result)
    {
        public IEnumerable<string> HintNames => Result.GeneratedSources.Select(source => source.HintName);

        public string Provider => Result.GeneratedSources
            .Where(source => source.HintName == "GeneratedTypeProvider.g.cs")
            .Select(source => source.SourceText.ToString())
            .SingleOrDefault() ?? string.Empty;

        public string Source(string hintName) => Result.GeneratedSources.Single(source => source.HintName == hintName).SourceText.ToString();
    }

    /// <summary>A file the package's targets pass as an AdditionalFile, marked with its kind.</summary>
    private sealed class SnapshotText(string path, string kind, string content) : AdditionalText
    {
        public string Kind { get; } = kind;

        public string Content { get; } = content;

        public override string Path { get; } = path;

        public SnapshotText WithContent(string newContent) => new(Path, Kind, newContent);

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(Content, Encoding.UTF8);
    }

    private sealed class TestOptionsProvider(IReadOnlyDictionary<string, string> global) : AnalyzerConfigOptionsProvider
    {
        private static readonly TestOptions None = new(new Dictionary<string, string>());

        public override AnalyzerConfigOptions GlobalOptions { get; } = new TestOptions(global);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => None;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) =>
            textFile is SnapshotText { Kind.Length: > 0 } snapshot
                ? new TestOptions(new Dictionary<string, string> { [SnapshotFileMetadata] = snapshot.Kind })
                : None;
    }

    private sealed class TestOptions(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value) => values.TryGetValue(key, out value);
    }
}
