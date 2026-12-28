using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class ResearchTests
{
    [Fact]
    public async Task OnlyApprovedEvidenceEntersEditorialContext()
    {
        var store = new MemoryDocumentStore();
        var factory = new FactoryService(store, null!, null!);
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], default);
        var workspace = new ResearchWorkspace(store, factory, null!);
        var source = new[] { new ResearchSource("https://example.com/spec", "Stock is counted.") };
        await Assert.ThrowsAsync<DomainException>(() => workspace.Create(project.Value.Id, "Stock", "Finding",
            [new("http://example.com", "Evidence")], default));
        var note = await workspace.Create(project.Value.Id, "Stock", "Finding", source, default);
        var editorial = new EditorialEngine(store, factory, null!);
        Assert.Empty((await editorial.Context(project.Value.Id, null, null, default)).Research!);
        await workspace.Decide(note.Value.Id, note.Revision, true, "Reviewed", default);
        Assert.Single((await editorial.Context(project.Value.Id, null, null, default)).Research!);
        await Assert.ThrowsAsync<ConcurrencyException>(() => workspace.Decide(note.Value.Id, note.Revision, false, "Changed", default));
    }
}
