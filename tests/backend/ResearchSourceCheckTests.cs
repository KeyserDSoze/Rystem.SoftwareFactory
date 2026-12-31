using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class ResearchSourceCheckTests
{
    private sealed class Reader(string text) : IResearchPageReader
    {
        public int Calls;
        public Task<ResearchSource> Read(string url, CancellationToken ct)
        {
            Calls++;
            if (url.Contains("blocked")) throw new HttpRequestException("Unavailable");
            return Task.FromResult(new ResearchSource(url, text));
        }
    }

    [Fact]
    public async Task ChecksRecordExcerptMatchesWithoutApprovingTheFinding()
    {
        var store = new MemoryDocumentStore(); var factory = new FactoryService(store, null!, null!);
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], default);
        var reader = new Reader("Stock is\n counted. Other details.");
        var workspace = new ResearchWorkspace(store, factory, null!, pageReader: reader);
        var note = await workspace.Create(project.Value.Id, "Stock", "Finding", [
            new("https://docs.example.com/a", "Stock is counted."),
            new("https://docs.example.com/b", "Different claim"),
            new("https://blocked.example.com/c", "Claim")], default);
        var first = await workspace.VerifySource(note.Value.Id, note.Revision, 0, default);
        Assert.Equal("pending", first.Value.Status);
        var check = Assert.Single(first.Value.SourceChecks!);
        Assert.Equal("matched", check.Result); Assert.Equal(64, check.PageTextSha256.Length);
        await Assert.ThrowsAsync<ConcurrencyException>(() => workspace.VerifySource(note.Value.Id, note.Revision, 1, default));
        Assert.Equal(1, reader.Calls);
        var second = await workspace.VerifySource(note.Value.Id, first.Revision, 1, default);
        Assert.Equal("not-found", second.Value.SourceChecks!.Single(c => c.SourceIndex == 1).Result);
        await Assert.ThrowsAsync<HttpRequestException>(() => workspace.VerifySource(note.Value.Id, second.Revision, 2, default));
        await Assert.ThrowsAsync<DomainException>(() => workspace.VerifySource(note.Value.Id, second.Revision, 3, default));
        var approved = await workspace.Decide(note.Value.Id, second.Revision, true, "Reviewed manually", default);
        await Assert.ThrowsAsync<DomainException>(() => workspace.VerifySource(note.Value.Id, approved.Revision, 0, default));
        Assert.Equal("approved", approved.Value.Status);
        Assert.Equal(2, approved.Value.SourceChecks!.Length);
    }
}
