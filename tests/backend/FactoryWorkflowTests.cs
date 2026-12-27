using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.IO.Compression;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class FactoryWorkflowTests
{
    private sealed class FakeAi : IAiRouter
    {
        public List<(string Task, string? Target)> Calls { get; } = [];
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Calls.Add((task, settings.Routes.GetValueOrDefault(task)?.FirstOrDefault()?.IntegrationId));
            var response = task switch
            {
                "brainstorm" => "Track inventory.",
                "analysis" => JsonSerializer.Serialize(new
                {
                    features = new[] { new { id = "stock", name = "Stock", description = "Track stock", children = Array.Empty<object>(),
                        acceptanceCriteria = new[] { "Stock is listed" },
                        flows = new[] { new { id = "stock-list", description = "List stock", featureIds = new[] { "stock" },
                            steps = new[] { "Open stock" }, expected = "Items are visible" } } } }
                }),
                "test-design" => """{"artifacts":[{"path":"tests/backend/StockTests.cs","content":"test"}]}""",
                "implementation" => """{"artifacts":[{"path":"src/backend/Domains/Stock.cs","content":"code"}]}""",
                _ => "Review complete"
            };
            return Task.FromResult(response);
        }
    }

    private sealed class NoReplicas : ISettingsReplica
    {
        public Task Export(string provider, string target, FactorySettings settings, CancellationToken ct) => throw new NotSupportedException();
        public Task<FactorySettings> Import(string provider, string target, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public async Task WorkflowExportsSpecKitAndRequiresLeasedEvidence()
    {
        var store = new MemoryDocumentStore();
        var ai = new FakeAi();
        var factory = new FactoryService(store, ai, new NoReplicas());
        var queue = new VerificationQueue(store, factory);
        var ct = CancellationToken.None;
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], ct);
        var id = project.Value.Id;
        project = await factory.Advance(id, project.Revision, ct);
        Assert.Equal(ProjectStage.DesignReady, project.Value.Stage);
        project = await factory.Change(id, project.Revision, p => p.ApproveDesign(), ct);
        project = await factory.Advance(id, project.Revision, ct);
        Assert.Contains(project.Value.Artifacts, a => a.Path == ".specify/templates/spec-template.md");
        Assert.Contains(project.Value.Artifacts, a => a.Path == "specs/001-stock/spec.md");
        project = await factory.Change(id, project.Revision, p => p.ApproveScript(), ct);
        project = await factory.Advance(id, project.Revision, ct);
        await queue.Enqueue(id, project.Revision, ct);
        var red = (await queue.Claim(ct))!;
        await Assert.ThrowsAsync<DomainException>(() => queue.Complete(red.Id, Guid.NewGuid(), true, false, "failed", ct));
        await queue.Complete(red.Id, red.Lease!.Value, true, false, "One assertion failed", ct);
        project = await factory.Project(id, ct);
        Assert.Equal(ProjectStage.RedVerified, project.Value.Stage);
        project = await factory.Advance(id, project.Revision, ct);
        await queue.Enqueue(id, project.Revision, ct);
        var green = (await queue.Claim(ct))!;
        await queue.Complete(green.Id, green.Lease!.Value, false, true, "One test passed", ct);
        project = await factory.Project(id, ct);
        project = await factory.Advance(id, project.Revision, ct);
        Assert.Equal(ProjectStage.Reviewed, project.Value.Stage);
        using var archive = new ZipArchive(new MemoryStream(FactoryService.Archive(project.Value)));
        Assert.NotNull(archive.GetEntry("reports/test-evidence.json"));
        Assert.NotNull(archive.GetEntry("reports/ai-review.md"));
    }

    [Fact]
    public async Task AutomaticModeQueuesVerificationAndCompletes()
    {
        var store = new MemoryDocumentStore();
        var factory = new FactoryService(store, new FakeAi(), new NoReplicas());
        var queue = new VerificationQueue(store, factory);
        var pilot = new Autopilot(store, factory, queue);
        var ct = CancellationToken.None;
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], ct);
        var id = project.Value.Id;
        await pilot.Start(id, 1, ct);
        for (var i = 0; i < 12; i++)
        {
            await pilot.Tick(ct);
            var job = await queue.Claim(ct);
            if (job is not null)
                await queue.Complete(job.Id, job.Lease!.Value, job.Phase == "red", job.Phase == "green", "Test evidence", ct);
        }
        Assert.Equal(ProjectStage.Reviewed, (await factory.Project(id, ct)).Value.Stage);
        Assert.Equal("completed", (await pilot.Get(id, ct))!.Value.Status);
    }

    [Fact]
    public async Task RoleCanOverrideTaskRoute()
    {
        var store = new MemoryDocumentStore();
        var ai = new FakeAi();
        var factory = new FactoryService(store, ai, new NoReplicas());
        var settings = FactorySettings.Default() with
        {
            Integrations = [new("primary", "https://api.openai.com/v1", "model", "openai"),
                new("alternate", "https://api.openai.com/v1", "model", "openai")],
            Routes = new() { ["brainstorm"] = [new("primary")] },
            Roles = [new("creative", "Explore", "brainstorm", [new("alternate")])]
        };
        await factory.SaveSettings(settings, 0, CancellationToken.None);
        var project = await factory.Create("Inventory", "Track stock", null, ["dotnet"], CancellationToken.None);
        await factory.Advance(project.Value.Id, project.Revision, CancellationToken.None);
        Assert.Contains(ai.Calls, call => call.Task == "brainstorm" && call.Target == "alternate");
    }

    [Fact]
    public void ScaffoldIncludesOnlySelectedNativeProjectsAndTheirTests()
    {
        var project = SoftwareProject.Create(Guid.NewGuid(), "Scene", "Build scene", platforms: ["ios", "android", "unreal", "blender"])
            with { Features = [new Feature("scene", "Scene", "Create a scene", [])] };
        var files = Scaffold.Generate(project);
        foreach (var path in new[] { "src/ios/project.yml", "tests/ios/UI/StarterUITests.swift",
            "src/android/app/build.gradle.kts", "tests/android/instrumented/StarterUiTest.kt",
            "src/unreal/FactoryGame.uproject", "tests/unreal/FactoryTests.cpp",
            "src/blender/scene.py", "tests/blender/test_scene.py" })
            Assert.Contains(files, f => f.Path == path);
        Assert.DoesNotContain(files, f => f.Path == "src/frontend/package.json");
        var approved = project with { Stage = ProjectStage.ScriptApproved, Artifacts = files };
        var updated = approved.SetTests([new("tests/unreal/FactoryTests.cpp", "replacement")]);
        Assert.Equal("replacement", Assert.Single(updated.Artifacts, f => f.Path == "tests/unreal/FactoryTests.cpp").Content);
    }

    [Fact]
    public async Task WorkersOnlyClaimProjectsTheyCanRunAndInfrastructureErrorsStopAutopilot()
    {
        var store = new MemoryDocumentStore();
        var factory = new FactoryService(store, new FakeAi(), new NoReplicas());
        var queue = new VerificationQueue(store, factory);
        var pilot = new Autopilot(store, factory, queue);
        var ct = CancellationToken.None;
        var project = await factory.Create("Scene", "Build scene", null, ["dotnet", "blender"], ct);
        await pilot.Start(project.Value.Id, 2, ct);
        for (var i = 0; i < 6; i++) await pilot.Tick(ct);
        Assert.Null(await queue.Claim(ct, ["dotnet", "react"]));
        var job = Assert.IsType<VerificationJob>(await queue.Claim(ct, ["dotnet", "blender"]));
        await queue.Complete(job.Id, job.Lease!.Value, false, false, "Tool unavailable", ct, infrastructureError: true);
        await pilot.Tick(ct);
        Assert.Equal("failed", (await pilot.Get(project.Value.Id, ct))!.Value.Status);
        Assert.Equal("error", Assert.Single(await queue.ForProject(project.Value.Id, ct)).Status);
    }

    [Fact]
    public void GeneratedBrowserTestsBuildTheBackendBeforeStartingIt()
    {
        var project = SoftwareProject.Create(Guid.NewGuid(), "Inventory", "Track stock", platforms: ["dotnet", "react"])
            with { Features = [new Feature("stock", "Stock", "Track stock", [])] };
        var config = Assert.Single(Scaffold.Generate(project), a => a.Path == "tests/frontend/playwright.config.ts");
        Assert.Contains("dotnet build ../../src/backend/Applications/Applications.csproj --no-restore -m:1 -nr:false && dotnet run --no-build", config.Content);
        Assert.Contains("timeout: 180000", config.Content);
    }

    [Fact]
    public async Task StaleWritesAreRejected()
    {
        var store = new MemoryDocumentStore();
        await store.Save("test", "one", "first", 0, CancellationToken.None);
        await Assert.ThrowsAsync<ConcurrencyException>(() => store.Save("test", "one", "second", 0, CancellationToken.None));
    }
}
