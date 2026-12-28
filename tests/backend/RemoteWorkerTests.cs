using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Security.Cryptography;
using Xunit;

namespace Factory.Tests;

public sealed class RemoteWorkerTests
{
    private sealed class Unused : IAiRouter, ISettingsReplica
    {
        public Task<string> Complete(FactorySettings s, string t, string i, string input, CancellationToken ct) => throw new NotSupportedException();
        public Task Export(string p, string t, FactorySettings s, CancellationToken ct) => throw new NotSupportedException();
        public Task<FactorySettings> Import(string p, string t, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public async Task CredentialsAreScopedRevocableAndNeverListed()
    {
        var store = new MemoryDocumentStore();
        var registry = new WorkerRegistry(store);
        var ct = CancellationToken.None;
        var issued = await registry.Create("Linux PC", ["dotnet", "react"], ct);
        var identity = await registry.Authenticate(issued.Token, ct);
        Assert.NotNull(identity);
        Assert.Equal(issued.Worker.Id, identity.Id);
        Assert.Null(await registry.Authenticate(issued.Token + "x", ct));
        Assert.DoesNotContain(issued.Token, System.Text.Json.JsonSerializer.Serialize(await registry.List(ct)));
        await registry.Revoke(identity.Id, ct);
        Assert.Null(await registry.Authenticate(issued.Token, ct));
        await Assert.ThrowsAsync<DomainException>(() => registry.Create("PC", ["unknown"], ct));
    }

    [Fact]
    public async Task LeaseIsBoundToWorkerAndExactArchiveAndStructuredReport()
    {
        var store = new MemoryDocumentStore();
        var unused = new Unused();
        var factory = new FactoryService(store, unused, unused);
        var queue = new VerificationQueue(store, factory);
        var ct = CancellationToken.None;
        var p = await factory.Create("Inventory", "Track stock", null, ["dotnet"], ct);
        p = await factory.Change(p.Value.Id, p.Revision, x => x with { Stage = ProjectStage.TestsReady,
            Artifacts = [new("platforms.json", "[\"dotnet\"]")] }, ct);
        await queue.Enqueue(p.Value.Id, p.Revision, ct);
        var worker = Guid.NewGuid();
        var job = (await queue.Claim(ct, ["dotnet"], worker))!;
        Assert.Equal(["dotnet"], job.Platforms!);
        var lease = job.Lease!.Value;
        await Assert.ThrowsAsync<DomainException>(() => queue.Archive(job.Id, lease, ct, Guid.NewGuid()));
        await Assert.ThrowsAsync<DomainException>(() => queue.Archive(job.Id, lease, ct));
        var bytes = await queue.Archive(job.Id, lease, ct, worker);
        Assert.Equal(bytes, await queue.Archive(job.Id, lease, ct, worker));
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var checks = new[] { new VerificationCheck("StockTest", "failed", "dotnet") };
        await Assert.ThrowsAsync<DomainException>(() => queue.Complete(job.Id, lease, true, false, "failed", ct,
            workerId: worker, report: new("bad", checks)));
        await Assert.ThrowsAsync<DomainException>(() => queue.Complete(job.Id, lease, true, false, "failed", ct,
            workerId: Guid.NewGuid(), report: new(hash, checks)));
        await queue.Complete(job.Id, lease, true, false, "failed", ct, workerId: worker, report: new(hash, checks));
        var finished = Assert.Single(await queue.ForProject(p.Value.Id, ct));
        Assert.Equal("succeeded", finished.Status);
        Assert.Equal("failed", Assert.Single(finished.Report!.Checks).Status);
        Assert.Equal(ProjectStage.RedVerified, (await factory.Project(p.Value.Id, ct)).Value.Stage);
    }
}
