using System.Reflection;
using AwesomeAssertions;
using Kontent.Ai.Delivery.Abstractions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Kontent.Ai.Delivery.SourceGeneration.Tests;

public class ContentTypeGeneratorTests
{
    private static readonly MetadataReference[] References =
    [
        MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
        MetadataReference.CreateFromFile(typeof(ITypeProvider).Assembly.Location),
    ];

    [Fact]
    public void Generator_EmitsTheMarkerAttributeAsInternal()
    {
        // Every referencing assembly gets its own copy of this attribute. A public one puts the same
        // type name in each of them, so two such projects referencing each other stop compiling with
        // CS0436/CS0433 - and the fix would be for the consumer to drop a project reference.
        var result = RunGenerator("");

        result.Compilation.Assembly.GetTypeByMetadataName("Kontent.Ai.Delivery.Attributes.ContentTypeCodenameAttribute")!
            .DeclaredAccessibility.Should().Be(Accessibility.Internal);
    }

    [Theory]
    [InlineData("""[ContentTypeCodename("article")] public class Article { }""", "TestApp.Models.Article")]
    [InlineData("""[ContentTypeCodename("article")] public record Article { }""", "TestApp.Models.Article")]
    [InlineData("""[ContentTypeCodename("article")] internal class Article { }""", "TestApp.Models.Article")]
    [InlineData("""public class Outer { [ContentTypeCodename("article")] public class Article { } }""", "TestApp.Models.Outer+Article")]
    [InlineData("""internal class Outer { [ContentTypeCodename("article")] protected internal class Article { } }""", "TestApp.Models.Outer+Article")]
    public void Generator_WithSupportedType_MapsItBothWays(string declaration, string typeName)
    {
        var result = RunGenerator(declaration);

        result.Diagnostics.Should().BeEmpty();
        var provider = result.LoadProvider();
        var type = provider.GetType("article");
        type.Should().NotBeNull();
        type.FullName.Should().Be(typeName);
        provider.GetCodename(type).Should().Be("article");
        provider.GetType("ARTICLE").Should().Be(type);
        provider.GetType("unknown").Should().BeNull();
        provider.GetCodename(typeof(string)).Should().BeNull();
    }

    [Fact]
    public void Generator_WithNoContentTypes_EmitsNoProvider()
    {
        // Runtime discovery checks the app before its references. An empty provider in an app whose models live in
        // a referenced project would be found first and map nothing.
        var result = RunGenerator("public class Article { }");

        result.Diagnostics.Should().BeEmpty();
        result.ProviderSource.Should().BeNull();
    }

    [Fact]
    public void Generator_WithCodenamesDifferingOnlyInCase_ReportsBothAndMapsTheRest()
    {
        var result = RunGenerator("""
            [ContentTypeCodename("Article")] public class First { }
            [ContentTypeCodename("ARTICLE")] public class Second { }
            [ContentTypeCodename("home")] public class Home { }
            """);

        result.Diagnostics.Should().AllSatisfy(d =>
        {
            d.Id.Should().Be("KDSG001");
            d.GetMessage().Should().Be("Duplicate codename 'Article' used by: First, Second");
        });
        result.Diagnostics.Select(result.TextAt).Should().BeEquivalentTo(
            """ContentTypeCodename("Article")""",
            """ContentTypeCodename("ARTICLE")""");
        var provider = result.LoadProvider();
        provider.GetType("article").Should().BeNull();
        provider.GetType("home").Should().NotBeNull();
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    public void Generator_WithBlankCodename_ReportsInvalidCodename(string codename)
    {
        var result = RunGenerator($"[ContentTypeCodename({codename})] public class Article {{ }}");

        result.Diagnostics.Should().ContainSingle().Which.Id.Should().Be("KDSG002");
        result.ProviderSource.Should().BeNull();
    }

    // A struct compiles and deserializes, but the SDK hydrates elements on the deserialized instance and
    // a struct's would be lost in a copy - so it is refused at build time rather than emptied at runtime.
    [Theory]
    [InlineData("""[ContentTypeCodename("article")] public interface Article { }""")]
    [InlineData("""[ContentTypeCodename("article")] public abstract class Article { }""")]
    [InlineData("""[ContentTypeCodename("article")] public struct Article { }""")]
    [InlineData("""[ContentTypeCodename("article")] public class Article<T> { }""")]
    [InlineData("""public class Outer<T> { [ContentTypeCodename("article")] public class Article { } }""")]
    public void Generator_WithUnsupportedType_ReportsUnsupportedTargetType(string declaration) =>
        AssertRejected(declaration, "KDSG003");

    [Theory]
    [InlineData("""public class Outer { [ContentTypeCodename("article")] private class Article { } }""")]
    [InlineData("""public class Outer { [ContentTypeCodename("article")] protected class Article { } }""")]
    [InlineData("""public class Outer { [ContentTypeCodename("article")] private protected class Article { } }""")]
    [InlineData("""public class Outer { private class Inner { [ContentTypeCodename("article")] public class Article { } } }""")]
    [InlineData("""[ContentTypeCodename("article")] file class Article { }""")]
    public void Generator_WithInaccessibleType_ReportsInaccessibleTargetType(string declaration) =>
        AssertRejected(declaration, "KDSG004");

    [Fact]
    public void Generator_OrdersEntriesByCodenameIgnoringCase()
    {
        var source = RunGenerator("""
            [ContentTypeCodename("Zebra")] public class Zebra { }
            [ContentTypeCodename("mango")] public class Mango { }
            [ContentTypeCodename("apple")] public class Apple { }
            """).ProviderSource;

        source.Should().NotBeNull();
        string[] codenames = ["Zebra", "mango", "apple"];
        codenames.OrderBy(codename => source.IndexOf($"\"{codename}\"", StringComparison.Ordinal))
            .Should().Equal("apple", "mango", "Zebra");
    }

    [Fact]
    public void Generator_WithCodenameThatNeedsEscaping_MapsItVerbatim()
    {
        const string codename = "quote \" back\\slash \r\n \t \0 \u2028 \u0085 café";

        var provider = RunGenerator(
            $"[ContentTypeCodename({SymbolDisplay.FormatLiteral(codename, quote: true)})] public class Article {{ }}").LoadProvider();

        var type = provider.GetType(codename);
        type.Should().NotBeNull();
        provider.GetCodename(type).Should().Be(codename);
    }

    private static void AssertRejected(string declaration, string diagnosticId)
    {
        var result = RunGenerator(declaration);

        var diagnostic = result.Diagnostics.Should().ContainSingle().Subject;
        diagnostic.Id.Should().Be(diagnosticId);
        diagnostic.GetMessage().Should().Contain("'Article'");
        result.ProviderSource.Should().BeNull();
    }

    private static GeneratorResult RunGenerator(string declarations)
    {
        var source = $"""
            using Kontent.Ai.Delivery.Attributes;

            namespace TestApp.Models;

            {declarations}
            """;
        var compilation = CSharpCompilation.Create(
            assemblyName: "TestAssembly",
            syntaxTrees: [CSharpSyntaxTree.ParseText(source)],
            references: References,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var runResult = CSharpGeneratorDriver.Create(new ContentTypeGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics)
            .GetRunResult();

        return new GeneratorResult(
            source,
            output,
            diagnostics,
            runResult.GeneratedTrees
                .SingleOrDefault(tree => tree.FilePath.EndsWith("GeneratedTypeProvider.g.cs", StringComparison.Ordinal))?.ToString());
    }

    private sealed record GeneratorResult(
        string Source, Compilation Compilation, IReadOnlyList<Diagnostic> Diagnostics, string? ProviderSource)
    {
        public string TextAt(Diagnostic diagnostic) =>
            Source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length);

        public ITypeProvider LoadProvider()
        {
            using var stream = new MemoryStream();
            Compilation.Emit(stream).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

            var provider = Assembly.Load(stream.ToArray())
                .GetType("Kontent.Ai.Delivery.Generated.GeneratedTypeProvider", throwOnError: true)!;
            return (ITypeProvider)Activator.CreateInstance(provider)!;
        }
    }
}
