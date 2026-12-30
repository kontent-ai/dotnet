using AwesomeAssertions;
using Kontent.Ai.Management.Annotations;
using Kontent.Ai.Management.Conversion;
using System.Reflection;
using System.Reflection.Emit;
using ModelsArticle = MyProject.Models.Article;
using StubsArticle = Kontent.Ai.Management.Tests.Fixtures.StubModels.Article;

namespace Kontent.Ai.Management.Tests.Conversion;

public class ContentTypeRegistryTests
{
    private const string ModelsArticleId = "5568750a-d7fd-51fa-a8bb-a08940ac5395";
    private const string StubsArticleId = "11111111-1111-1111-1111-111111111111";

    [ContentType("idless")]
    private sealed record IdlessArticle : IElementsModel;

    [Fact]
    public void Register_IndexesTypeById()
    {
        var registry = new ContentTypeRegistry();

        registry.Register(typeof(ModelsArticle));

        registry.ResolveById(ModelsArticleId).Should().Be<ModelsArticle>();
    }

    [Fact]
    public void Register_SameTypeTwice_IsIdempotent()
    {
        var registry = new ContentTypeRegistry();

        registry.Register(typeof(ModelsArticle));
        registry.Register(typeof(ModelsArticle));

        registry.ResolveById(ModelsArticleId).Should().Be<ModelsArticle>();
    }

    [Fact]
    public void Register_SharedCodenameDistinctIds_ResolvesEachById()
    {
        // Two types share `[ContentType("article")]` but carry distinct ids — resolution is by id, so both coexist.
        var registry = new ContentTypeRegistry();
        registry.Register(typeof(ModelsArticle));
        registry.Register(typeof(StubsArticle));

        registry.ResolveById(ModelsArticleId).Should().Be<ModelsArticle>();
        registry.ResolveById(StubsArticleId).Should().Be<StubsArticle>();
    }

    [Fact]
    public void EnsureRegistered_SameTypeTwice_IsIdempotent()
    {
        var registry = new ContentTypeRegistry();

        registry.EnsureRegistered(typeof(ModelsArticle));
        registry.EnsureRegistered(typeof(ModelsArticle));

        registry.ResolveById(ModelsArticleId).Should().Be<ModelsArticle>();
    }

    [Fact]
    public void EnsureRegistered_CollidingId_Throws()
    {
        // Two types claiming one id cannot both be resolved — the read-path entry stays strict on id, not codename.
        var registry = new ContentTypeRegistry();
        registry.EnsureRegistered(typeof(ModelsArticle));

        var act = () => registry.EnsureRegistered(DefineIdClashingArticle());

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{ModelsArticleId}*");
    }

    [Fact]
    public void EnsureRegistered_NonContentType_IsNoOp()
    {
        // Unlike Register, the read-path entry tolerates a root that isn't a content-type record.
        var registry = new ContentTypeRegistry();

        var act = () => registry.EnsureRegistered(typeof(string));

        act.Should().NotThrow();
        registry.ResolveById(ModelsArticleId).Should().BeNull();
    }

    [Fact]
    public void ResolveById_UnknownId_ReturnsNull()
    {
        var registry = new ContentTypeRegistry();

        registry.ResolveById("00000000-0000-0000-0000-000000000000").Should().BeNull();
    }

    [Fact]
    public void Register_NonContentTypeRecord_Throws()
    {
        var registry = new ContentTypeRegistry();

        var act = () => registry.Register(typeof(string));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Register_TypeWithoutId_Throws()
    {
        // Silently registering nothing would surface much later as an "unregistered component type" read failure.
        var registry = new ContentTypeRegistry();

        var act = () => registry.Register(typeof(IdlessArticle));

        act.Should().Throw<ArgumentException>().WithMessage("*without an id*");
    }

    [Fact]
    public void Scan_OnIdCollidingAssembly_ThrowsLoudly()
    {
        // Shared codenames across co-located model sets are fine: resolution is by id. An id claimed by two types is
        // not, and Scan must surface that.
        var registry = new ContentTypeRegistry();
        registry.Register(typeof(ModelsArticle));

        var act = () => registry.Scan(DefineIdClashingArticle().Assembly);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{ModelsArticleId}*");
    }

    // A content-type record claiming ModelsArticle's id. It lives in an assembly of its own, because in this one it
    // would fail every typed read through a client that scans for its models.
    private static Type DefineIdClashingArticle()
    {
        var type = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("ClashingModels"), AssemblyBuilderAccess.Run)
            .DefineDynamicModule("ClashingModels")
            .DefineType("IdClashingArticle", TypeAttributes.Public, parent: null, [typeof(IElementsModel)]);
        type.SetCustomAttribute(new CustomAttributeBuilder(
            typeof(ContentTypeAttribute).GetConstructor([typeof(string), typeof(string)])!, ["clashing", ModelsArticleId]));

        return type.CreateType();
    }
}
