using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class PlatformMergeTests
{
    private static Feature Feature() => new("stock", "Stock", "Track", [], ["Listed"],
        [new("list", "List", ["stock"], ["Open"], "Listed")]);

    [Fact]
    public async Task IndependentPlatformChangesMergeBeforeScaffold()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var merges = new DesignMerges(store, factory);
        var target = await factory.Create("App", "Brief", null, ["dotnet"], default);
        target = await factory.Change(target.Value.Id, target.Revision, p => p.SetDesign([Feature()]).ApproveDesign(), default);
        var source = await merges.Fork(target.Value.Id, target.Revision, "Alternative", default);
        target = await factory.Change(target.Value.Id, target.Revision, p => p.SetPlatforms(["dotnet", "react"]), default);
        source = await factory.Change(source.Value.Id, source.Revision, p => p.SetPlatforms(["dotnet", "ios"]), default);
        var preview = await merges.Preview(target.Value.Id, source.Value.Id, source.Revision, default);
        Assert.True(preview.Platforms.Changed); Assert.False(preview.Platforms.Conflict);
        var merged = await merges.Apply(target.Value.Id, target.Revision, source.Value.Id, source.Revision, [], null, default);
        Assert.Equal(["dotnet", "react", "ios"], merged.Value.Platforms);
        Assert.Equal(ProjectStage.DesignReady, merged.Value.Stage);
    }

    [Fact]
    public async Task EmptyCombinedPlatformsRequireExplicitChoice()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var merges = new DesignMerges(store, factory);
        var target = await factory.Create("App", "Brief", null, ["dotnet", "react"], default);
        target = await factory.Change(target.Value.Id, target.Revision, p => p.SetDesign([Feature()]), default);
        var source = await merges.Fork(target.Value.Id, target.Revision, "Alternative", default);
        target = await factory.Change(target.Value.Id, target.Revision, p => p.SetPlatforms(["dotnet"]), default);
        source = await factory.Change(source.Value.Id, source.Revision, p => p.SetPlatforms(["react"]), default);
        Assert.True((await merges.Preview(target.Value.Id, source.Value.Id, source.Revision, default)).Platforms.Conflict);
        await Assert.ThrowsAsync<DomainException>(() => merges.Apply(target.Value.Id, target.Revision, source.Value.Id, source.Revision, [], null, default));
        var merged = await merges.Apply(target.Value.Id, target.Revision, source.Value.Id, source.Revision, [], null, default, "theirs");
        Assert.Equal(["react"], merged.Value.Platforms);
        Assert.Throws<DomainException>(() => merged.Value.SetPlatforms([]));
        Assert.Throws<DomainException>(() => (merged.Value with { Stage = ProjectStage.ScriptReady }).SetPlatforms(["dotnet"]));
    }
}
