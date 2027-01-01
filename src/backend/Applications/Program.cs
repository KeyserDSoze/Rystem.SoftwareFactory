using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
// OAuth callback query strings contain single-use authorization codes.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
{
    builder.Services.AddOpenTelemetry()
        .ConfigureResource(r => r.AddService("software-factory-api"))
        .WithTracing(t => t.AddAspNetCoreInstrumentation(o => o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/api/oauth"))
            .AddHttpClientInstrumentation(o => o.FilterHttpRequestMessage = r => !r.Options.TryGetValue(ResearchPageTransport.PrivateRequest, out _)).AddOtlpExporter())
        .WithMetrics(m => m.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation().AddOtlpExporter());
    builder.Logging.AddOpenTelemetry(o =>
    {
        o.IncludeFormattedMessage = true;
        o.IncludeScopes = true;
        o.AddOtlpExporter();
    });
}
var adminToken = builder.Configuration["Security:AdminToken"];
var runnerToken = builder.Configuration["Security:RunnerToken"];
if (string.IsNullOrWhiteSpace(adminToken) || adminToken.Length < 24)
    throw new InvalidOperationException("Set Security__AdminToken to a secret of at least 24 characters.");
if (!string.IsNullOrEmpty(runnerToken) && (runnerToken.Length < 24 || runnerToken == adminToken))
    throw new InvalidOperationException("Use a distinct runner token of at least 24 characters.");

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddHttpClient("ai", c => c.Timeout = TimeSpan.FromSeconds(90))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHttpClient("replicas", c => c.Timeout = TimeSpan.FromSeconds(60));
builder.Services.AddScoped<AiRouter>();
builder.Services.AddScoped<IAiRouter>(s => s.GetRequiredService<AiRouter>());
builder.Services.AddScoped<IEmbeddingRouter>(s => s.GetRequiredService<AiRouter>());
builder.Services.AddScoped<SemanticIndex>();
builder.Services.AddScoped<IAiCapabilityProbe, AiCapabilityProbe>();
builder.Services.AddScoped<IOAuthConnections, OAuthConnections>();
builder.Services.AddHttpClient("oauth", c => c.Timeout = TimeSpan.FromSeconds(20)).RemoveAllLoggers()
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<ISettingsReplica, SettingsReplica>();
builder.Services.AddScoped<FactoryService>();
builder.Services.AddScoped<VerificationQueue>();
builder.Services.AddScoped<WorkerRegistry>();
builder.Services.AddScoped<ISourceRepository, GitHubSourceRepository>();
builder.Services.AddScoped<RepositoryWorkflow>();
builder.Services.AddHttpClient("github-source", c => c.Timeout = TimeSpan.FromSeconds(60))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<Autopilot>();
builder.Services.AddScoped<ProjectWorkflow>();
builder.Services.AddScoped<ProjectTeamAssignments>();
builder.Services.AddScoped<ProjectStakeholderService>();
builder.Services.AddScoped<ArtifactAnnotations>();
builder.Services.AddScoped<Copilot>();
builder.Services.AddScoped<McpGateway>();
builder.Services.AddScoped<ResearchWorkspace>();
builder.Services.AddScoped<IResearchSearchProvider, BraveResearchSearch>();
builder.Services.AddScoped<IResearchSearchProvider, TavilyResearchSearch>();
builder.Services.AddScoped<IResearchSearch, ResearchSearchRouter>();
builder.Services.AddSingleton<ResearchPagePolicy>();
builder.Services.AddScoped<IResearchPageReader, ResearchPageReader>();
builder.Services.AddHttpClient("research-page", c => c.Timeout = TimeSpan.FromSeconds(15)).RemoveAllLoggers()
    .ConfigurePrimaryHttpMessageHandler(sp => ResearchPageTransport.Create(sp.GetRequiredService<ResearchPagePolicy>()));
builder.Services.AddHttpClient("research-search", c => c.Timeout = TimeSpan.FromSeconds(20)).RemoveAllLoggers()
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<ProjectMerges>();
builder.Services.AddScoped<DesignMerges>();
builder.Services.AddScoped<VersionReview>();
builder.Services.AddScoped<AiHistoryRetention>();
var origins = (builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
foreach (var origin in origins)
    if (!Uri.TryCreate(origin, UriKind.Absolute, out var u) || u.Scheme != "https" ||
        u.AbsolutePath != "/" || u.Query.Length != 0 || u.Fragment.Length != 0 || u.UserInfo.Length != 0)
        throw new InvalidOperationException("CORS origins must be HTTPS origins without paths.");
if (origins.Length > 0)
    builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins.Select(x => x.TrimEnd('/')).ToArray())
        .AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddHostedService<Factory.Applications.AutopilotWorker>();
builder.Services.AddHostedService<Factory.Applications.AiTraceRecoveryWorker>();
var memory = builder.Configuration.GetValue<bool>("Storage:UseMemory");
if (memory)
    builder.Services.AddSingleton<IDocumentStore, MemoryDocumentStore>();
else
{
    var connection = builder.Configuration.GetConnectionString("Factory")
        ?? throw new InvalidOperationException("Configure ConnectionStrings__Factory.");
    builder.Services.AddSingleton(NpgsqlDataSource.Create(connection));
    builder.Services.AddSingleton<PostgresDocumentStore>();
    builder.Services.AddSingleton<IDocumentStore>(sp => sp.GetRequiredService<PostgresDocumentStore>());
}

var app = builder.Build();
if (!memory) await app.Services.GetRequiredService<PostgresDocumentStore>().Initialize(CancellationToken.None);
if (origins.Length > 0) app.UseCors();

static bool Matches(string? supplied, string? expected)
{
    if (string.IsNullOrEmpty(expected) || supplied is null) return false;
    return CryptographicOperations.FixedTimeEquals(
        SHA256.HashData(Encoding.UTF8.GetBytes(supplied)),
        SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
}

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/worker/jobs"))
    {
        var authorization = context.Request.Headers.Authorization.ToString();
        var registry = context.RequestServices.GetRequiredService<WorkerRegistry>();
        var worker = authorization.StartsWith("Bearer ", StringComparison.Ordinal)
            ? await registry.Authenticate(authorization[7..], context.RequestAborted) : null;
        if (worker is null) { context.Response.StatusCode = 401; return; }
        context.Items["factory-worker"] = worker;
    }
    else if (context.Request.Path != "/health" && !(HttpMethods.IsGet(context.Request.Method) &&
        (context.Request.Path == "/api/oauth/github/callback" || context.Request.Path == "/api/oauth/google/callback" ||
         context.Request.Path == "/api/oauth/onedrive/callback")))
    {
        var token = context.Request.Headers.Authorization.ToString();
        var expected = context.Request.Path.StartsWithSegments("/api/runner") ? runnerToken : adminToken;
        if (!token.StartsWith("Bearer ", StringComparison.Ordinal) || !Matches(token[7..], expected))
        {
            context.Response.StatusCode = 401;
            return;
        }
    }
    try { await next(context); }
    catch (Exception ex) when (ex is DomainException or ConcurrencyException or KeyNotFoundException or ExternalServiceException or SemanticProviderException or HttpRequestException)
    {
        context.Response.StatusCode = ex switch
        {
            ConcurrencyException => 409,
            KeyNotFoundException => 404,
            ExternalServiceException or SemanticProviderException or HttpRequestException => 503,
            _ => 400
        };
        var message = ex is HttpRequestException ? "External service unavailable." : ex.Message;
        await context.Response.WriteAsJsonAsync(new { error = message });
    }
});

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
var api = app.MapGroup("/api");
api.MapGet("/suites", (FactoryService s, CancellationToken ct) => s.Suites(ct));
api.MapPost("/suites", (NameRequest r, FactoryService s, CancellationToken ct) => s.CreateSuite(r.Name, ct));
api.MapGet("/projects", (FactoryService s, CancellationToken ct) => s.Projects(ct));
api.MapPost("/projects", (CreateProject r, FactoryService s, CancellationToken ct) => s.Create(r.Name, r.Brief, r.SuiteId, r.Platforms, ct));
api.MapGet("/projects/{id:guid}", (Guid id, FactoryService s, CancellationToken ct) => s.Project(id, ct));
api.MapGet("/projects/{id:guid}/forks", (Guid id, ProjectMerges m, CancellationToken ct) => m.Forks(id, ct));
api.MapPost("/projects/{id:guid}/fork", (Guid id, ProjectForkRequest r, ProjectMerges m, CancellationToken ct) =>
    m.Fork(id, r.Revision, r.Name, ct));
api.MapPost("/projects/{id:guid}/merge/preview", (Guid id, MergePreviewRequest r, ProjectMerges m, CancellationToken ct) =>
    m.Preview(id, r.SourceId, r.SourceRevision, ct));
api.MapPost("/projects/{id:guid}/merge", (Guid id, MergeApplyRequest r, ProjectMerges m, CancellationToken ct) =>
    m.Apply(id, r.Revision, r.SourceId, r.SourceRevision, r.Resolutions, ct));
api.MapGet("/projects/{id:guid}/versions", (Guid id, FactoryService s, CancellationToken ct) => s.Versions(id, ct));
api.MapGet("/projects/{id:guid}/versions/{revision:long}", (Guid id, long revision, FactoryService s, CancellationToken ct) => s.Version(id, revision, ct));
api.MapGet("/projects/{id:guid}/version-comparison", (Guid id, long from, long to, VersionReview r, CancellationToken ct) => r.Compare(id, from, to, ct));
api.MapGet("/projects/{id:guid}/version-comparison/proposals", (Guid id, VersionReview r, CancellationToken ct) => r.Proposals(id, ct));
api.MapPost("/projects/{id:guid}/version-comparison/explain", (Guid id, VersionExplainRequest r, VersionReview v, CancellationToken ct) =>
    v.Explain(id, r.Revision, r.From, r.To, r.Path, r.Instructions, ct));
api.MapPost("/projects/{id:guid}/version-comparison/regenerate", (Guid id, VersionRegenerateRequest r, VersionReview v, CancellationToken ct) =>
    v.Regenerate(id, r.Revision, r.From, r.Path, r.Instructions, ct));
api.MapPost("/projects/{id:guid}/versions/{target:long}/restore", async (Guid id, long target, RevisionRequest r, FactoryService s, Autopilot p, CancellationToken ct) =>
{
    if ((await p.Get(id, ct))?.Value.Status is "running" or "waiting")
        throw new DomainException("Stop autopilot before restoring a project version.");
    return await s.Restore(id, target, r.Revision, ct);
});
api.MapGet("/projects/{id:guid}/design/forks", (Guid id, DesignMerges m, CancellationToken ct) => m.Forks(id, ct));
api.MapPost("/projects/{id:guid}/design/fork", (Guid id, ProjectForkRequest r, DesignMerges m, CancellationToken ct) =>
    m.Fork(id, r.Revision, r.Name, ct));
api.MapPost("/projects/{id:guid}/design/merge/preview", (Guid id, MergePreviewRequest r, DesignMerges m, CancellationToken ct) =>
    m.Preview(id, r.SourceId, r.SourceRevision, ct));
api.MapPost("/projects/{id:guid}/design/merge", (Guid id, DesignMergeRequest r, DesignMerges m, CancellationToken ct) =>
    m.Apply(id, r.Revision, r.SourceId, r.SourceRevision, r.Resolutions, r.OrderChoice, ct, r.PlatformChoice));
api.MapPut("/projects/{id:guid}/platforms", async (Guid id, PlatformRequest r, FactoryService s, Autopilot p, CancellationToken ct) =>
{
    if ((await p.Get(id, ct))?.Value.Status is "running" or "waiting")
        throw new DomainException("Stop autopilot before changing platforms.");
    return await s.Change(id, r.Revision, project => project.SetPlatforms(r.Platforms), ct);
});
api.MapPost("/projects/{id:guid}/design", (Guid id, DesignRequest r, FactoryService s, CancellationToken ct) =>
    s.Change(id, r.Revision, p => p.SetDesign(r.Features), ct));
api.MapPost("/projects/{id:guid}/approve-design", (Guid id, RevisionRequest r, FactoryService s, CancellationToken ct) =>
    s.Change(id, r.Revision, p => p.ApproveDesign(), ct));
api.MapPost("/projects/{id:guid}/approve-script", (Guid id, RevisionRequest r, FactoryService s, CancellationToken ct) =>
    s.Change(id, r.Revision, p => p.ApproveScript(), ct));
api.MapPost("/projects/{id:guid}/advance", (Guid id, RevisionRequest r, FactoryService s, CancellationToken ct) => s.Advance(id, r.Revision, ct));
api.MapGet("/projects/{id:guid}/autopilot", async (Guid id, Autopilot pilot, CancellationToken ct) =>
{
    var session = await pilot.Get(id, ct);
    return session is null ? Results.NoContent() : Results.Ok(session.Value);
});
api.MapPost("/projects/{id:guid}/autopilot/start", (Guid id, AutopilotStart r, Autopilot pilot, CancellationToken ct) =>
    pilot.Start(id, r.MaxRepairs, ct, r.MaxAiCalls, r.AutoApproveDesign, r.AutoApproveScaffold, r.UseTeamWorkflow, r.AutoApplyTeamWork, r.ChoiceMode));
api.MapGet("/projects/{id:guid}/autopilot/plan", (Guid id, Autopilot pilot, CancellationToken ct) => pilot.Plan(id, ct));
api.MapGet("/projects/{id:guid}/autopilot/preferences", (Guid id, Autopilot pilot, CancellationToken ct) => pilot.Preferences(id, ct));
api.MapPut("/projects/{id:guid}/autopilot/preferences", (Guid id, AutopilotPreferencesRequest r, Autopilot pilot, CancellationToken ct) =>
    pilot.SavePreferences(id, r.Value, r.Revision, ct));
api.MapPost("/projects/{id:guid}/autopilot/start-saved", (Guid id, Autopilot pilot, CancellationToken ct) =>
    pilot.StartWithPreferences(id, ct));
api.MapPost("/projects/{id:guid}/autopilot/stop", (Guid id, Autopilot pilot, CancellationToken ct) => pilot.Stop(id, ct));
api.MapPost("/projects/{id:guid}/autopilot/resume", (Guid id, Autopilot pilot, CancellationToken ct) => pilot.Resume(id, ct));
api.MapGet("/projects/{id:guid}/feature-plan", async (Guid id, FactoryService s, CancellationToken ct) =>
    FeaturePlanner.Plan((await s.Project(id, ct)).Value.Features));
api.MapGet("/projects/{id:guid}/checkpoints", async (Guid id, FactoryService s, IDocumentStore store, IAiRouter ai, CancellationToken ct) =>
{
    await s.Project(id, ct);
    return await new SquadExecution(store, ai).History(id, ct);
});
api.MapGet("/projects/{id:guid}/proposals", (Guid id, Copilot c, CancellationToken ct) => c.Proposals(id, ct));
api.MapGet("/projects/{id:guid}/semantic", (Guid id, SemanticIndex index, CancellationToken ct) => index.Status(id, ct));
api.MapPost("/projects/{id:guid}/semantic/build", (Guid id, RevisionRequest r, SemanticIndex index, CancellationToken ct) => index.Build(id, r.Revision, ct));
api.MapPost("/projects/{id:guid}/semantic/search", (Guid id, SemanticSearchRequest r, SemanticIndex index, CancellationToken ct) =>
    index.Search(id, r.Query, r.IncludeSuite, ct));
api.MapGet("/team/roles/catalog", () => SoftwareTeamCatalog.Roles);
api.MapGet("/projects/{id:guid}/team", (Guid id, ProjectTeamAssignments t, CancellationToken ct) => t.Get(id, ct));
api.MapPut("/projects/{id:guid}/team", (Guid id, ProjectTeamSelectionRequest r, ProjectTeamAssignments t, CancellationToken ct) =>
    t.Save(id, r.Revision, new(r.PresetIds), ct));
api.MapGet("/projects/{id:guid}/work/plan", (Guid id, ProjectWorkflow e, CancellationToken ct) => e.Plan(ct, id));
api.MapGet("/work/{id:guid}/budget", async (Guid id, ProjectWorkflow work, IDocumentStore store, CancellationToken ct) =>
{
    var run = await work.Get(id, ct);
    return await new AiBudgetLedger(store).History(run.Value.Id, ct);
});
api.MapGet("/projects/{id:guid}/work", (Guid id, ProjectWorkflow e, CancellationToken ct) => e.Runs(id, ct));
api.MapGet("/work/plan", (ProjectWorkflow e, CancellationToken ct) => e.Plan(ct));
api.MapPost("/projects/{id:guid}/work", (Guid id, ProjectWorkStart r, ProjectWorkflow e, CancellationToken ct) =>
    e.Start(id, r.Revision, r.Kind, r.FeatureId, ct, choiceMode: r.ChoiceMode, mode: r.Mode, sourceRunId: r.SourceRunId, sourceRunRevision: r.SourceRunRevision, findingIndexes: r.FindingIndexes, objective: r.Objective, artifactPaths: r.ArtifactPaths));
api.MapGet("/work/{id:guid}", (Guid id, ProjectWorkflow e, CancellationToken ct) => e.Get(id, ct));
api.MapPost("/work/{id:guid}/step", (Guid id, RevisionRequest r, ProjectWorkflow e, CancellationToken ct) => e.Step(id, r.Revision, ct));
api.MapPost("/work/{id:guid}/apply", async (Guid id, RevisionRequest r, ProjectWorkflow e, Autopilot p, CancellationToken ct) =>
{
    var run = await e.Get(id, ct);
    if ((await p.Get(run.Value.ProjectId, ct))?.Value.Status == "running")
        throw new DomainException("Pause autopilot before applying a project work candidate.");
    return await e.Apply(id, r.Revision, ct);
});
api.MapPost("/work/{id:guid}/cancel", async (Guid id, RevisionRequest r, ProjectWorkflow e, Autopilot p, CancellationToken ct) =>
{
    var run = await e.Get(id, ct);
    if ((await p.Get(run.Value.ProjectId, ct))?.Value.Status == "running")
        throw new DomainException("Pause autopilot before cancelling a project work run.");
    return await e.Cancel(id, r.Revision, ct);
});
api.MapPost("/work/{id:guid}/fork", (Guid id, ProjectWorkFork r, ProjectWorkflow e, CancellationToken ct) =>
    e.Fork(id, r.Revision, r.Round, r.Candidate, ct));
api.MapPost("/work/{id:guid}/ideas/select", async (Guid id, IdeaSelectionRequest r, ProjectWorkflow e, Autopilot p, CancellationToken ct) =>
{
    var run = await e.Get(id, ct);
    if ((await p.Get(run.Value.ProjectId, ct))?.Value.Status == "running")
        throw new DomainException("Pause autopilot before selecting ideas.");
    return await e.SelectIdeas(id, r.Revision, r.Indexes, ct);
});
api.MapPost("/work/{id:guid}/choices/resolve", async (Guid id, ProjectChoicesRequest r, ProjectWorkflow e, Autopilot p, CancellationToken ct) =>
{
    var run = await e.Get(id, ct);
    if ((await p.Get(run.Value.ProjectId, ct))?.Value.Status == "running")
        throw new DomainException("Pause autopilot before resolving project choices.");
    return await e.ResolveChoices(id, r.Revision, r.Selections, ct);
});
api.MapPost("/work/{id:guid}/research/resolve", async (Guid id, ResolveResearchRequest r, ProjectWorkflow e, Autopilot p, CancellationToken ct) =>
{
    var run = await e.Get(id, ct);
    if ((await p.Get(run.Value.ProjectId, ct))?.Value.Status == "running")
        throw new DomainException("Pause autopilot before resolving research.");
    return await e.ResolveResearch(id, r.Revision, r.Approve, r.Finding, r.Sources, r.Reason, ct, r.VerifySources);
});
// Compatibility routes for existing clients.
api.MapGet("/projects/{id:guid}/editorial", (Guid id, ProjectWorkflow e, CancellationToken ct) => e.Runs(id, ct));
api.MapGet("/editorial/plan", (ProjectWorkflow e, CancellationToken ct) => e.Plan(ct));
api.MapPost("/projects/{id:guid}/editorial", (Guid id, ProjectWorkStart r, ProjectWorkflow e, CancellationToken ct) =>
    e.Start(id, r.Revision, r.Kind, r.FeatureId, ct, choiceMode: r.ChoiceMode, mode: r.Mode, sourceRunId: r.SourceRunId, sourceRunRevision: r.SourceRunRevision, findingIndexes: r.FindingIndexes, objective: r.Objective, artifactPaths: r.ArtifactPaths));
api.MapGet("/editorial/{id:guid}", (Guid id, ProjectWorkflow e, CancellationToken ct) => e.Get(id, ct));
api.MapPost("/editorial/{id:guid}/step", (Guid id, RevisionRequest r, ProjectWorkflow e, CancellationToken ct) => e.Step(id, r.Revision, ct));
api.MapPost("/editorial/{id:guid}/apply", async (Guid id, RevisionRequest r, ProjectWorkflow e, Autopilot p, CancellationToken ct) =>
{
    var run = await e.Get(id, ct);
    if ((await p.Get(run.Value.ProjectId, ct))?.Value.Status == "running")
        throw new DomainException("Pause autopilot before applying a project work candidate.");
    return await e.Apply(id, r.Revision, ct);
});
api.MapPost("/editorial/{id:guid}/cancel", async (Guid id, RevisionRequest r, ProjectWorkflow e, Autopilot p, CancellationToken ct) =>
{
    var run = await e.Get(id, ct);
    if ((await p.Get(run.Value.ProjectId, ct))?.Value.Status == "running")
        throw new DomainException("Pause autopilot before cancelling a project work run.");
    return await e.Cancel(id, r.Revision, ct);
});
api.MapPost("/editorial/{id:guid}/fork", (Guid id, ProjectWorkFork r, ProjectWorkflow e, CancellationToken ct) =>
    e.Fork(id, r.Revision, r.Round, r.Candidate, ct));
api.MapPost("/editorial/{id:guid}/research/resolve", async (Guid id, ResolveResearchRequest r, ProjectWorkflow e, Autopilot p, CancellationToken ct) =>
{
    var run = await e.Get(id, ct);
    if ((await p.Get(run.Value.ProjectId, ct))?.Value.Status == "running")
        throw new DomainException("Pause autopilot before resolving research.");
    return await e.ResolveResearch(id, r.Revision, r.Approve, r.Finding, r.Sources, r.Reason, ct, r.VerifySources);
});
api.MapPost("/projects/{id:guid}/research/search", (Guid id, ResearchSearchRequest r, ResearchWorkspace w, CancellationToken ct) =>
    w.DiscoverAuthorized(id, r.Query, r.Providers, ct));
api.MapGet("/projects/{id:guid}/research/search-providers", (Guid id, ResearchWorkspace w, CancellationToken ct) =>
    w.SearchProviders(id, ct));
api.MapPost("/projects/{id:guid}/research/read-page", (Guid id, ResearchPageRequest r, ResearchWorkspace w, CancellationToken ct) =>
    w.ReadPage(id, r.Url, ct));
api.MapPost("/projects/{id:guid}/research/check-source", (Guid id, ResearchSource r, ResearchWorkspace w, CancellationToken ct) =>
    w.CheckSource(id, r, 0, ct));
api.MapGet("/projects/{id:guid}/research", (Guid id, ResearchWorkspace r, CancellationToken ct) => r.List(id, ct));
api.MapPost("/projects/{id:guid}/research", (Guid id, ResearchCreate r, ResearchWorkspace w, CancellationToken ct) =>
    r.Synthesize ? w.Synthesize(id, r.Topic, r.Sources, ct) : w.Create(id, r.Topic, r.Finding, r.Sources, ct));
api.MapPost("/research/{id:guid}/decide", (Guid id, ResearchDecision r, ResearchWorkspace w, CancellationToken ct) =>
    w.Decide(id, r.Revision, r.Approve, r.Reason, ct));
api.MapPost("/research/{id:guid}/verify-source", (Guid id, ResearchSourceVerification r, ResearchWorkspace w, CancellationToken ct) =>
    w.VerifySource(id, r.Revision, r.SourceIndex, ct));
api.MapPost("/research/{id:guid}/assess-source", (Guid id, ResearchAssessmentRequest r, ResearchWorkspace w, CancellationToken ct) =>
    w.AssessSource(id, r.Revision, r.SourceIndex, r.Assessment, ct));
api.MapGet("/projects/{id:guid}/decisions", (Guid id, ProjectWorkflow e, CancellationToken ct) => e.Memory(id, ct));
api.MapPost("/projects/{id:guid}/decisions", (Guid id, DecisionRequest r, ProjectWorkflow e, CancellationToken ct) =>
    e.Remember(id, r.Topic, r.Decision, r.Reason, ct));
api.MapGet("/projects/{id:guid}/annotations", (Guid id, string? path, ArtifactAnnotations a, CancellationToken ct) => a.List(id, path, ct));
api.MapGet("/projects/{id:guid}/annotations/search", (Guid id, string? path, string? status, string? tag, int? offset, ArtifactAnnotations a, CancellationToken ct) =>
    a.Search(id, new(path, status, tag, offset ?? 0), ct));
api.MapPost("/projects/{id:guid}/annotations/status-batch", (Guid id, AnnotationBatchRequest r, ArtifactAnnotations a, CancellationToken ct) =>
    a.SetStatuses(id, r.Changes, ct));
api.MapPost("/projects/{id:guid}/annotations", (Guid id, AnnotationCreateRequest r, ArtifactAnnotations a, CancellationToken ct) =>
    a.Create(id, r.ProjectRevision, r.Path, r.Start, r.Quote, r.Body, ct, tag: r.Tag));
api.MapPost("/projects/{id:guid}/annotations/{threadId:guid}/reply", (Guid id, Guid threadId, AnnotationReplyRequest r, ArtifactAnnotations a, CancellationToken ct) =>
    a.Reply(id, threadId, r.Revision, r.Body, ct));
api.MapPost("/projects/{id:guid}/annotations/{threadId:guid}/resolve", (Guid id, Guid threadId, AnnotationResolveRequest r, ArtifactAnnotations a, CancellationToken ct) =>
    a.Resolve(id, threadId, r.Revision, r.Resolved, ct));
api.MapPost("/projects/{id:guid}/annotations/{threadId:guid}/tag", (Guid id, Guid threadId, AnnotationTagRequest r, ArtifactAnnotations a, CancellationToken ct) =>
    a.SetTag(id, threadId, r.Revision, r.Tag, ct));
api.MapPost("/projects/{id:guid}/annotations/{threadId:guid}/status", (Guid id, Guid threadId, AnnotationStatusRequest r, ArtifactAnnotations a, CancellationToken ct) =>
    a.SetStatus(id, threadId, r.Revision, r.Status, ct));
api.MapGet("/projects/{id:guid}/annotation-proposals", (Guid id, Copilot c, CancellationToken ct) => c.AnnotationProposals(id, ct));
api.MapPost("/copilot/annotation-proposals/{id:guid}/decide", (Guid id, CopilotDecision r, Copilot c, CancellationToken ct) =>
    c.DecideAnnotation(id, r.Undo, r.Reject, ct));
api.MapGet("/projects/{id:guid}/stakeholders", (Guid id, ProjectStakeholderService s, CancellationToken ct) => s.Get(id, ct));
api.MapPut("/projects/{id:guid}/stakeholders", (Guid id, StakeholderRequest r, ProjectStakeholderService s, CancellationToken ct) =>
    s.Save(id, r.Revision, new(r.Personas), ct));
api.MapGet("/projects/{id:guid}/decision-proposals", (Guid id, Copilot c, CancellationToken ct) => c.ProjectDecisionProposals(id, ct));
api.MapPost("/copilot/decision-proposals/{id:guid}/decide", (Guid id, CopilotDecision r, Copilot c, CancellationToken ct) =>
    c.DecideProjectDecision(id, r.Undo, r.Reject, ct));
api.MapGet("/projects/{id:guid}/guidance", (Guid id, ProjectWorkflow e, CancellationToken ct) => e.Guidance(id, ct));
api.MapPut("/projects/{id:guid}/guidance", (Guid id, GuidanceRequest r, ProjectWorkflow e, CancellationToken ct) =>
    e.SaveGuidance(id, r.Text, r.Revision, ct));
api.MapGet("/projects/{id:guid}/context", (Guid id, string? query, string? featureId, ProjectWorkflow e, CancellationToken ct) =>
    e.Context(id, query, featureId, ct));
api.MapGet("/projects/{id:guid}/search", (Guid id, string query, ProjectWorkflow e, CancellationToken ct) => e.Search(id, query, ct));
api.MapPost("/mcp", async (System.Text.Json.JsonElement request, HttpContext context, McpGateway gateway, CancellationToken ct) =>
{
    if (context.Request.Headers.TryGetValue("Origin", out var origin))
    {
        var value = origin.ToString().TrimEnd('/');
        var sameOrigin = context.Request.Scheme + "://" + context.Request.Host;
        if (value != sameOrigin && !origins.Any(o => o.TrimEnd('/') == value)) return Results.StatusCode(403);
    }
    var (body, status) = await gateway.Handle(request, ct);
    return body is null ? Results.StatusCode(status) : Results.Json(body, statusCode: status);
});
api.MapGet("/copilot/pages/{page}", (string page) => CopilotPages.Get(page));
api.MapGet("/copilot/tools", () => Copilot.Tools);
api.MapGet("/copilot/preferences", (Copilot c, CancellationToken ct) => c.Preferences(ct));
api.MapPut("/copilot/preferences", (CopilotPreferencesRequest r, Copilot c, CancellationToken ct) =>
    c.SavePreferences(r.Value, r.Revision, ct));
api.MapGet("/copilot/sessions", (string page, Guid? projectId, Copilot c, CancellationToken ct) => c.Sessions(page, projectId, ct));
api.MapGet("/ai/capabilities", async (IDocumentStore store, CancellationToken ct) =>
    (await store.List<AiCapabilitySnapshot>("ai-capabilities", ct)).Select(x => x.Value));
api.MapPost("/ai/capabilities/probe", async (CapabilityProbeRequest r, IAiCapabilityProbe probe, FactoryService factory, CancellationToken ct) =>
    await probe.Probe((await factory.Settings(ct)).Value, r.IntegrationId, r.TestTools, ct));
api.MapGet("/copilot/stream-available", (Copilot c, CancellationToken ct) => c.CanStream(ct));
api.MapPost("/copilot/stream", async (CopilotTurnRequest r, Copilot c, HttpContext http, CancellationToken ct) =>
{
    http.Response.ContentType = "text/event-stream";
    http.Response.Headers.CacheControl = "no-store";
    async Task Send(object item)
    {
        await http.Response.WriteAsync("data: " + System.Text.Json.JsonSerializer.Serialize(item,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) + "\n\n", ct);
        await http.Response.Body.FlushAsync(ct);
    }
    try
    {
        await foreach (var item in c.StreamTurn(r.Context, r.SessionId, r.Message, ct)) await Send(item);
    }
    catch (Exception ex) when (!ct.IsCancellationRequested)
    {
        // Keep provider details and credentials out of the stream.
        await Send(new { kind = "error", text = ex is DomainException or ConcurrencyException ? ex.Message : "Streaming failed. Retry or use the standard reply." });
    }
});
api.MapPost("/copilot/turn", (CopilotTurnRequest r, Copilot c, CancellationToken ct) =>
    c.Turn(r.Context, r.SessionId, r.Message, ct));
api.MapPost("/copilot/proposals/{id:guid}/decide", (Guid id, CopilotDecision r, Copilot c, CancellationToken ct) =>
    c.Decide(id, r.Undo, r.Reject, ct));
api.MapGet("/projects/{id:guid}/team-selection-proposals", (Guid id, Copilot c, CancellationToken ct) => c.TeamSelectionProposals(id, ct));
api.MapPost("/copilot/team-selection-proposals/{id:guid}/decide", (Guid id, CopilotDecision r, Copilot c, CancellationToken ct) =>
    c.DecideTeamSelection(id, r.Undo, r.Reject, ct));
api.MapGet("/projects/{id:guid}/stakeholder-proposals", (Guid id, Copilot c, CancellationToken ct) => c.StakeholderProposals(id, ct));
api.MapPost("/copilot/stakeholder-proposals/{id:guid}/decide", (Guid id, CopilotDecision r, Copilot c, CancellationToken ct) =>
    c.DecideStakeholders(id, r.Undo, r.Reject, ct));
api.MapGet("/projects/{id:guid}/guidance-proposals", (Guid id, Copilot c, CancellationToken ct) => c.GuidanceProposals(id, ct));
api.MapPost("/copilot/guidance-proposals/{id:guid}/decide", (Guid id, CopilotDecision r, Copilot c, CancellationToken ct) =>
    c.DecideGuidance(id, r.Undo, r.Reject, ct));
api.MapGet("/projects/{id:guid}/autopilot-preferences-proposals", (Guid id, Copilot c, CancellationToken ct) =>
    c.AutopilotPreferencesProposals(id, ct));
api.MapPost("/copilot/autopilot-preferences-proposals/{id:guid}/decide", (Guid id, CopilotDecision r, Copilot c, CancellationToken ct) =>
    c.DecideAutopilotPreferences(id, r.Undo, r.Reject, ct));
api.MapGet("/copilot/team-proposals", (Copilot c, CancellationToken ct) => c.TeamProposals(ct));
api.MapPost("/copilot/team-proposals/{id:guid}/decide", (Guid id, CopilotDecision r, Copilot c, CancellationToken ct) =>
    c.DecideTeam(id, r.Undo, r.Reject, ct));
api.MapPost("/projects/{id:guid}/repair", (Guid id, RevisionRequest r, FactoryService s, CancellationToken ct) => s.Repair(id, r.Revision, ct));
api.MapPost("/projects/{id:guid}/run", async (Guid id, RevisionRequest r, FactoryService s, CancellationToken ct) =>
{
    var current = await s.Project(id, ct);
    if (current.Revision != r.Revision) throw new ConcurrencyException();
    for (var i = 0; i < 6 && current.Value.Stage is ProjectStage.Draft or ProjectStage.DesignApproved or
        ProjectStage.ScriptApproved or ProjectStage.RedVerified or ProjectStage.GreenVerified; i++)
        current = await s.Advance(id, current.Revision, ct);
    return current;
});
api.MapGet("/projects/{id:guid}/archive", async (Guid id, FactoryService s, CancellationToken ct) =>
{
    var project = (await s.Project(id, ct)).Value;
    if (project.Stage == ProjectStage.Draft) throw new DomainException("No project artifacts yet.");
    return Results.File(FactoryService.Archive(project), "application/zip", $"factory-{id}.zip");
});
api.MapPost("/projects/{id:guid}/verify", (Guid id, RevisionRequest r, VerificationQueue q, CancellationToken ct) => q.Enqueue(id, r.Revision, ct));
api.MapGet("/projects/{id:guid}/jobs", (Guid id, VerificationQueue q, CancellationToken ct) => q.ForProject(id, ct));
api.MapGet("/settings", (FactoryService s, CancellationToken ct) => s.Settings(ct));
api.MapGet("/ai/traces", async (IDocumentStore store, CancellationToken ct) =>
    (await store.List<AiRequestTrace>("ai-request-trace", ct)).Select(x => x.Value)
        .OrderByDescending(x => x.StartedAt).Take(200).ToArray());
api.MapGet("/ai/traces/{id:guid}", async (Guid id, IDocumentStore store, CancellationToken ct) =>
    (await store.Get<AiRequestTrace>("ai-request-trace", id.ToString(), ct))?.Value ?? throw new KeyNotFoundException());
api.MapGet("/ai/usage", async (IDocumentStore store, CancellationToken ct) =>
    (await store.List<AiUsage>("ai-usage", ct)).Select(x => x.Value).OrderByDescending(x => x.At).Take(200).ToArray());
api.MapGet("/ai/usage/{id:guid}", async (Guid id, IDocumentStore store, CancellationToken ct) =>
{
    var usage = await store.Get<AiUsage>("ai-usage", id.ToString(), ct);
    return usage is null ? Results.NotFound() : Results.Ok(usage.Value);
});
api.MapPost("/ai/retention/preview", (AiRetentionPreviewRequest r, AiHistoryRetention retention, CancellationToken ct) =>
    retention.Preview(r.Days, DateTimeOffset.UtcNow, ct));
api.MapPost("/ai/retention/purge", (AiRetentionPurgeRequest r, AiHistoryRetention retention, CancellationToken ct) =>
    retention.Purge(r.Days, r.Selections, r.Confirmation, DateTimeOffset.UtcNow, ct));
api.MapPut("/settings", (SettingsRequest r, FactoryService s, CancellationToken ct) => s.SaveSettings(r.Value, r.Revision, ct));
api.MapGet("/oauth", (IOAuthConnections oauth, CancellationToken ct) => oauth.Status(ct));
api.MapPost("/oauth/{provider}/begin", (string provider, IOAuthConnections oauth, CancellationToken ct) => oauth.Begin(provider, ct));
api.MapPost("/oauth/{provider}/disconnect", async (string provider, IOAuthConnections oauth, CancellationToken ct) =>
{
    await oauth.Disconnect(provider, ct);
    return Results.NoContent();
});
api.MapGet("/oauth/{provider}/callback", async (string provider, string? state, string? code, string? error,
    IOAuthConnections oauth, HttpContext http, CancellationToken ct) =>
{
    http.Response.Headers.CacheControl = "no-store";
    http.Response.Headers["Referrer-Policy"] = "no-referrer";
    await oauth.Complete(provider, state ?? "", code, error is not null, ct);
    return Results.Text("Connection saved. You can close this tab and refresh the Software Factory settings.", "text/plain");
});
api.MapPost("/settings/{provider}/export", async (string provider, ReplicaRequest r, FactoryService s, CancellationToken ct) =>
{
    await s.ExportSettings(provider, r.Target, ct);
    return Results.NoContent();
});
api.MapPost("/settings/{provider}/import", (string provider, ReplicaImport r, FactoryService s, CancellationToken ct) =>
    s.ImportSettings(provider, r.Target, r.Revision, ct));

api.MapPost("/repositories/import", (RepositoryImport r, RepositoryWorkflow workflow, CancellationToken ct) =>
    workflow.Import(r.Name, r.Brief, r.SuiteId, r.Platforms, r.Repository, r.Branch, ct));
api.MapPost("/projects/{id:guid}/repository/publish", (Guid id, RepositoryPublish r, RepositoryWorkflow workflow, CancellationToken ct) =>
    workflow.Publish(id, r.Revision, r.Branch, r.PullRequest, ct));
api.MapGet("/workers", (WorkerRegistry registry, CancellationToken ct) => registry.List(ct));
api.MapPost("/workers", (WorkerCreate r, WorkerRegistry registry, CancellationToken ct) => registry.Create(r.Name, r.Capabilities, ct));
api.MapPost("/workers/{id:guid}/revoke", async (Guid id, WorkerRegistry registry, CancellationToken ct) =>
{
    await registry.Revoke(id, ct);
    return Results.NoContent();
});

static WorkerInfo Worker(HttpContext context) => (WorkerInfo)context.Items["factory-worker"]!;
var remote = api.MapGroup("/worker/jobs");
remote.MapPost("/claim", async (ClaimRequest r, HttpContext context, VerificationQueue q, CancellationToken ct) =>
{
    var worker = Worker(context);
    var capabilities = r.Capabilities ?? worker.Capabilities;
    if (capabilities.Any(c => !worker.Capabilities.Contains(c)))
        throw new DomainException("The worker cannot claim capabilities outside its registration.");
    var job = await q.Claim(ct, capabilities, worker.Id);
    return job is null ? Results.NoContent() : Results.Ok(job);
});
remote.MapGet("/{id:guid}/archive", async (Guid id, Guid lease, HttpContext context, VerificationQueue q, CancellationToken ct) =>
{
    var bytes = await q.Archive(id, lease, ct, Worker(context).Id);
    context.Response.Headers["X-Factory-Sha256"] = Convert.ToHexStringLower(SHA256.HashData(bytes));
    return Results.File(bytes, "application/zip");
});
remote.MapPost("/{id:guid}/complete", async (Guid id, WorkerCompletion r, HttpContext context, VerificationQueue q, CancellationToken ct) =>
{
    await q.Complete(id, r.Lease, r.ExpectedFailure, r.Passed, r.Summary, ct, r.InfrastructureError, Worker(context).Id, r.Report);
    return Results.NoContent();
});

var runner = api.MapGroup("/runner/jobs");
runner.MapPost("/claim", async (ClaimRequest r, VerificationQueue q, CancellationToken ct) =>
{
    var job = await q.Claim(ct, r.Capabilities);
    return job is null ? Results.NoContent() : Results.Ok(job);
});
runner.MapGet("/{id:guid}/archive", async (Guid id, Guid lease, VerificationQueue q, CancellationToken ct) =>
    Results.File(await q.Archive(id, lease, ct), "application/zip"));
runner.MapPost("/{id:guid}/complete", async (Guid id, CompletionRequest r, VerificationQueue q, CancellationToken ct) =>
{
    await q.Complete(id, r.Lease, r.ExpectedFailure, r.Passed, r.Summary, ct, r.InfrastructureError);
    return Results.NoContent();
});
app.Run();

public sealed record NameRequest(string Name);
public sealed record CreateProject(string Name, string Brief, Guid? SuiteId, string[]? Platforms);
public sealed record RevisionRequest(long Revision);
public sealed record DesignRequest(long Revision, Feature[] Features);
public sealed record SettingsRequest(long Revision, FactorySettings Value);
public sealed record CopilotPreferencesRequest(long Revision, CopilotPreferences Value);
public sealed record CopilotTurnRequest(CopilotContext Context, Guid? SessionId, string Message);
public sealed record CopilotDecision(bool Undo = false, bool Reject = false);
public sealed record ReplicaRequest(string Target);
public sealed record ReplicaImport(string Target, long Revision);
public sealed record ProjectForkRequest(long Revision, string Name);
public sealed record MergePreviewRequest(Guid SourceId, long SourceRevision);
public sealed record MergeApplyRequest(long Revision, Guid SourceId, long SourceRevision, MergeResolution[] Resolutions);
public sealed record ResearchCreate(string Topic, string Finding, ResearchSource[] Sources, bool Synthesize = false);
public sealed record ResearchDecision(long Revision, bool Approve, string Reason);
public sealed record ResearchSourceVerification(long Revision, int SourceIndex);
public sealed record ResearchAssessmentRequest(long Revision, int SourceIndex, ResearchAssessmentInput Assessment);
public sealed record RepositoryImport(string Name, string Brief, Guid? SuiteId, string[]? Platforms, string Repository, string Branch);
public sealed record RepositoryPublish(long Revision, string Branch, bool PullRequest);
public sealed record WorkerCreate(string Name, string[] Capabilities);
public sealed record WorkerCompletion(Guid Lease, bool ExpectedFailure, bool Passed, string Summary,
    bool InfrastructureError, VerificationReport? Report);
public sealed record ClaimRequest(string[]? Capabilities);
public sealed record CompletionRequest(Guid Lease, bool ExpectedFailure, bool Passed, string Summary, bool InfrastructureError = false);

public sealed record AutopilotStart(int MaxRepairs, int MaxAiCalls = 100, bool AutoApproveDesign = true, bool AutoApproveScaffold = true,
    bool UseTeamWorkflow = true, bool AutoApplyTeamWork = true, string ChoiceMode = "off")
{
    [JsonPropertyName("useEditorial"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LegacyUse { get => null; init { if (value.HasValue) UseTeamWorkflow = value.Value; } }
    [JsonPropertyName("autoApplyEditorial"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LegacyApply { get => null; init { if (value.HasValue) AutoApplyTeamWork = value.Value; } }
}
public sealed record ProjectWorkStart(long Revision, string Kind, string? FeatureId, string ChoiceMode = "off", string Mode = "create",
    Guid? SourceRunId = null, long? SourceRunRevision = null, int[]? FindingIndexes = null, string? Objective = null, string[]? ArtifactPaths = null);
public sealed record ProjectChoicesRequest(long Revision, ProjectChoiceSelection[] Selections);
public sealed record ProjectWorkFork(long Revision, int Round, string? Candidate);
public sealed record DecisionRequest(string Topic, string Decision, string Reason);
public sealed record GuidanceRequest(string Text, long Revision);
public sealed record AutopilotPreferencesRequest(AutopilotOptions Value, long Revision);

public sealed record ResearchSearchRequest(string Query, string[]? Providers = null);
public sealed record AiRetentionPreviewRequest(int Days);
public sealed record AiRetentionPurgeRequest(int Days, AiHistorySelection[]? Selections, string? Confirmation);
public sealed record ResearchPageRequest(string Url);
public sealed record VersionExplainRequest(long Revision, long From, long To, string? Path, string Instructions);
public sealed record VersionRegenerateRequest(long Revision, long From, string Path, string Instructions);
public sealed record ResolveResearchRequest(long Revision, bool Approve, string? Finding, ResearchSource[]? Sources, string Reason, bool VerifySources = false);

public sealed record DesignMergeRequest(long Revision, Guid SourceId, long SourceRevision, DesignResolution[] Resolutions, string? OrderChoice, string? PlatformChoice = null);

public sealed record ProjectTeamSelectionRequest(long Revision, Dictionary<string, string> PresetIds);

public sealed record PlatformRequest(long Revision, string[] Platforms);

public sealed record SemanticSearchRequest(string Query, bool IncludeSuite = false);

public sealed record IdeaSelectionRequest(long Revision, int[] Indexes);

public sealed record CapabilityProbeRequest(string IntegrationId, bool TestTools);

public sealed record StakeholderRequest(long Revision, StakeholderPersona[] Personas);

public sealed record AnnotationCreateRequest(long ProjectRevision, string Path, int Start, string Quote, string Body, string? Tag = null);
public sealed record AnnotationReplyRequest(long Revision, string Body);
public sealed record AnnotationResolveRequest(long Revision, bool Resolved);

public sealed record AnnotationStatusRequest(long Revision, string Status);

public sealed record AnnotationBatchRequest(AnnotationStatusChange[] Changes);
public sealed record AnnotationTagRequest(long Revision, string Tag);
