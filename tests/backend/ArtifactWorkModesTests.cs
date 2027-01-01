using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using System.Text.Json;
using Xunit;

namespace Factory.Tests;

public sealed class ArtifactWorkModesTests
{
    private sealed class Router : IAiRouter
    {
        public string Response = "";
        public string? Input;
        public Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        { Input = input; return Task.FromResult(Response); }
    }

    private static async Task<(FactoryService Factory, ProjectWorkflow Work, Stored<SoftwareProject> Project, Router Ai, string Path)> Setup(string kind)
    {
        var store = new MemoryDocumentStore(); var ai = new Router();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var feature = new Feature("stock", "Stock", "Manage stock", [], ["Valid stock"],
            [new("flow-stock", "Stock", ["stock"], ["Act"], "Result")]);
        project = await factory.Change(project.Value.Id, project.Revision, p => p.SetDesign([feature]).ApproveDesign()
            .SetScript([new("docs/design.md", "Base"), new("docs/other.md", "Other"), new("src/backend/App.csproj", "Project")]), default);
        if (kind is "tests" or "code")
            project = await factory.Change(project.Value.Id, project.Revision, p => p.ApproveScript()
                .SetTests([new("tests/Stock.cs", "Test"), new("tests/Other.cs", "Other")]), default);
        if (kind == "code")
            project = await factory.Change(project.Value.Id, project.Revision, p => p.RecordRed(true, "Failed")
                .SetCode([new("src/Stock.cs", "Code"), new("src/Other.cs", "Other")]), default);
        return (factory, new(store, factory, ai), project, ai, kind switch {
            "scaffold" => "docs/design.md", "tests" => "tests/Stock.cs", _ => "src/Stock.cs" });
    }

    private static string Payload(params Artifact[] artifacts) =>
        JsonSerializer.Serialize(new { artifacts }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Theory]
    [InlineData("scaffold", "complete")]
    [InlineData("tests", "complete")]
    [InlineData("code", "complete")]
    [InlineData("scaffold", "refine")]
    [InlineData("tests", "refine")]
    [InlineData("code", "refine")]
    [InlineData("scaffold", "rewrite")]
    [InlineData("tests", "rewrite")]
    [InlineData("code", "rewrite")]
    public async Task SelectedFilesAreReviewedBeforeApplication(string kind, string mode)
    {
        var (factory, work, project, ai, path) = await Setup(kind);
        var original = project.Value.Artifacts.Single(a => a.Path == path).Content;
        var run = await work.Start(project.Value.Id, project.Revision, kind, null, default, mode: mode,
            objective: mode == "complete" ? null : "Clarify behavior", artifactPaths: [path]);
        ai.Response = Payload(new Artifact(path, mode == "complete" ? original + "\nAdded" : "Changed"));
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Contains(path, ai.Input);
        if (mode != "complete") Assert.Contains("Clarify behavior", ai.Input);
        Assert.Equal(project.Revision, (await factory.Project(project.Value.Id, default)).Revision);
        while (run.Value.Phase is "review" or "decide")
        {
            ai.Response = run.Value.Phase == "review" ? """{"findings":[]}""" :
                """{"verdict":"approve","score":9,"reason":"Approved","actions":[]}""";
            run = await work.Step(run.Value.Id, run.Revision, default);
        }
        Assert.Equal("awaiting-approval", run.Value.Phase);
        await work.Apply(run.Value.Id, run.Revision, default);
        var updated = (await factory.Project(project.Value.Id, default)).Value;
        Assert.NotEqual(original, updated.Artifacts.Single(a => a.Path == path).Content);
        Assert.Equal(project.Value.Artifacts.Length, updated.Artifacts.Length);
        Assert.Equal(project.Value.Stage, updated.Stage);
        Assert.Equal(project.Value.Red, updated.Red);
        foreach (var a in project.Value.Artifacts.Where(a => a.Path != path))
            Assert.Equal(a.Content, updated.Artifacts.Single(b => b.Path == a.Path).Content);
    }

    [Theory]
    [InlineData("scaffold")]
    [InlineData("tests")]
    [InlineData("code")]
    public async Task RejectsUnsafeSelectionsAndUnscopedOrDestructiveCompletion(string kind)
    {
        var (factory, work, project, ai, path) = await Setup(kind);
        foreach (var paths in new string[][] { [], ["../bad"], [path, path], ["missing"], ["src/backend/App.csproj"] })
        {
            if (kind == "scaffold" && paths.SequenceEqual(["src/backend/App.csproj"])) continue;
            await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, kind, null,
                default, mode: "complete", artifactPaths: paths));
        }
        var run = await work.Start(project.Value.Id, project.Revision, kind, null, default, mode: "complete", artifactPaths: [path]);
        foreach (var payload in new[] { Payload(new Artifact(path, "Replacement")), Payload(new Artifact(path, "Other"), new Artifact("outside", "Extra")),
            Payload(new Artifact(path, project.Value.Artifacts.Single(a => a.Path == path).Content)), Payload() })
        {
            ai.Response = payload;
            await Assert.ThrowsAsync<DomainException>(() => work.Step(run.Value.Id, run.Revision, default));
        }
        await factory.Change(project.Value.Id, project.Revision, p => p with { Name = "Changed" }, default);
        await Assert.ThrowsAsync<ConcurrencyException>(() => work.Step(run.Value.Id, run.Revision, default));
    }

    [Theory]
    [InlineData("scaffold")]
    [InlineData("tests")]
    [InlineData("code")]
    public async Task ResolveUsesCurrentMatchingEvaluation(string kind)
    {
        var (_, work, project, ai, path) = await Setup(kind);
        var source = await work.Start(project.Value.Id, project.Revision, kind, null, default, mode: "evaluate");
        while (source.Value.Phase is "review" or "decide")
        {
            ai.Response = source.Value.Phase == "review"
                ? """{"findings":[{"severity":"minor","evidence":"Unclear","recommendation":"Clarify"}]}"""
                : """{"verdict":"revise","score":4,"reason":"Clarify","actions":[{"finding":0,"decision":"accept","reason":"Valid","fix":"Clarify"},{"finding":1,"decision":"accept","reason":"Valid","fix":"Clarify"}]}""";
            source = await work.Step(source.Value.Id, source.Revision, default);
        }
        await Assert.ThrowsAsync<ConcurrencyException>(() => work.Start(project.Value.Id, project.Revision, kind, null, default,
            mode: "resolve", sourceRunId: source.Value.Id, sourceRunRevision: source.Revision + 1, findingIndexes: [0], artifactPaths: [path]));
        var run = await work.Start(project.Value.Id, project.Revision, kind, null, default, mode: "resolve",
            sourceRunId: source.Value.Id, sourceRunRevision: source.Revision, findingIndexes: [0], artifactPaths: [path]);
        ai.Response = Payload(new Artifact(path, "Clarified"));
        run = await work.Step(run.Value.Id, run.Revision, default);
        Assert.Equal("review", run.Value.Phase);
        Assert.Contains("Clarify", ai.Input);
        Assert.Equal("evaluated", (await work.Get(source.Value.Id, default)).Value.Phase);
    }

    [Fact]
    public async Task ScopedEvaluationCannotResolveUnevaluatedFiles()
    {
        var (_, work, project, ai, path) = await Setup("tests");
        var source = await work.Start(project.Value.Id, project.Revision, "tests", null, default,
            mode: "evaluate", artifactPaths: [path]);
        Assert.Contains(path, source.Value.ArtifactPaths!);
        while (source.Value.Phase is "review" or "decide")
        {
            ai.Response = source.Value.Phase == "review"
                ? """{"findings":[{"severity":"minor","evidence":"Unclear","recommendation":"Clarify"}]}"""
                : """{"verdict":"revise","score":4,"reason":"Clarify","actions":[{"finding":0,"decision":"accept","reason":"Valid","fix":"Clarify"},{"finding":1,"decision":"accept","reason":"Valid","fix":"Clarify"}]}""";
            source = await work.Step(source.Value.Id, source.Revision, default);
        }
        await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, "tests", null, default,
            mode: "resolve", sourceRunId: source.Value.Id, sourceRunRevision: source.Revision,
            findingIndexes: [0], artifactPaths: ["tests/Other.cs"]));
        await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, "tests", null, default,
            mode: "create", artifactPaths: [path]));
    }

    [Fact]
    public async Task ForkCannotChangeUnselectedFilesOrRemoveContent()
    {
        var (_, work, project, ai, path) = await Setup("tests");
        var run = await work.Start(project.Value.Id, project.Revision, "tests", null, default,
            mode: "complete", artifactPaths: [path]);
        ai.Response = Payload(new Artifact(path, "Test\nAdded"));
        run = await work.Step(run.Value.Id, run.Revision, default);
        await Assert.ThrowsAsync<DomainException>(() => work.Fork(run.Value.Id, run.Revision, 1,
            Payload(new Artifact(path, "Test\nAdded"), new Artifact("tests/Other.cs", "Changed")), default));
        await Assert.ThrowsAsync<DomainException>(() => work.Fork(run.Value.Id, run.Revision, 1,
            Payload(new Artifact(path, "Changed")), default));
    }


    [Fact]
    public async Task SensitiveFilesAndLostFlowMarkersAreRejected()
    {
        var (factory, work, project, ai, path) = await Setup("tests");
        project = await factory.Change(project.Value.Id, project.Revision,
            p => p.RepairTests([new(path, "Test [flow:flow-stock]")]) with {
                Artifacts = [.. p.RepairTests([new(path, "Test [flow:flow-stock]")]).Artifacts, new(".env", "secret")] }, default);
        await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, "scaffold", null,
            default, mode: "evaluate", artifactPaths: [".env"]));
        var context = await work.Context(project.Value.Id, "tests", null, default, false);
        Assert.DoesNotContain(context.Files, f => f.Path == ".env");
        Assert.Empty(await work.Search(project.Value.Id, "secret", default));
        var run = await work.Start(project.Value.Id, project.Revision, "tests", null, default,
            mode: "rewrite", objective: "Clarify tests", artifactPaths: [path]);
        ai.Response = Payload(new Artifact(path, "Test without marker"));
        await Assert.ThrowsAsync<DomainException>(() => work.Step(run.Value.Id, run.Revision, default));
    }

    [Fact]
    public async Task SelectionRejectsOversizedInputAndMoreThanTwelvePaths()
    {
        var (factory, work, project, _, path) = await Setup("tests");
        project = await factory.Change(project.Value.Id, project.Revision, p =>
            p.RepairTests([new(path, new string('x', 200_001)),
                .. Enumerable.Range(0, 12).Select(i => new Artifact($"tests/Extra{i}.cs", "Test"))]), default);
        await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, "tests", null,
            default, mode: "evaluate", artifactPaths: [path]));
        await Assert.ThrowsAsync<DomainException>(() => work.Start(project.Value.Id, project.Revision, "tests", null,
            default, mode: "evaluate", artifactPaths: Enumerable.Range(0, 12).Select(i => $"tests/Extra{i}.cs")
                .Append("tests/Other.cs").ToArray()));
    }

}
