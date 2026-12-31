using Factory.Business;
using Factory.Domains;
using Factory.Infrastructures;
using Xunit;

namespace Factory.Tests;

public sealed class WorkInterruptionTests
{
    private sealed class BlockingAi : IAiRouter
    {
        public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Started.TrySetResult();
            try { await Task.Delay(Timeout.Infinite, ct); }
            catch (OperationCanceledException) { Cancelled.TrySetResult(); throw; }
            return "unreachable";
        }
    }

    private sealed class DelayedAi : IAiRouter
    {
        public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<string> Complete(FactorySettings settings, string task, string instruction, string input, CancellationToken ct)
        {
            Started.TrySetResult();
            await Release.Task; // Simulates a provider that ignores cancellation.
            return "Ideas";
        }
    }

    [Fact]
    public async Task LateProviderResponseCannotOverwriteCancellation()
    {
        var store = new MemoryDocumentStore(); var ai = new DelayedAi();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var run = await work.Start(project.Value.Id, project.Revision, "design", null, default);
        var step = work.Step(run.Value.Id, run.Revision, default);
        await ai.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var cancelled = await work.Cancel(run.Value.Id, run.Revision, default);
        ai.Release.TrySetResult();
        Assert.Equal(cancelled.Revision, (await step.WaitAsync(TimeSpan.FromSeconds(5))).Revision);
        Assert.Equal("cancelled", (await work.Get(run.Value.Id, default)).Value.Phase);
    }

    [Fact]
    public async Task ResumeWaitsForAnOldProviderThatIgnoresCancellation()
    {
        var store = new MemoryDocumentStore(); var ai = new DelayedAi();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var pilot = new Autopilot(store, factory, new VerificationQueue(store, factory), work);
        await pilot.Start(project.Value.Id, 0, default, useTeamWorkflow: true);
        var tick = pilot.Tick(default);
        await ai.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await pilot.Stop(project.Value.Id, default);
        await pilot.Resume(project.Value.Id, default);
        await pilot.Tick(default);
        Assert.Equal("running", (await pilot.Get(project.Value.Id, default))!.Value.Status);
        ai.Release.TrySetResult();
        await tick.WaitAsync(TimeSpan.FromSeconds(5));
        var run = Assert.Single(await work.Runs(project.Value.Id, default));
        Assert.Equal(0, run.Value.Calls);
        await pilot.Tick(default);
        Assert.Equal(1, Assert.Single(await work.Runs(project.Value.Id, default)).Value.Calls);
    }

    [Fact]
    public async Task CancelInterruptsAnActiveStepFromAnotherWorkflowInstance()
    {
        var store = new MemoryDocumentStore(); var ai = new BlockingAi();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var worker = new ProjectWorkflow(store, factory, ai);
        var controller = new ProjectWorkflow(store, factory, ai);
        var run = await worker.Start(project.Value.Id, project.Revision, "design", null, default);
        var step = worker.Step(run.Value.Id, run.Revision, default);
        await ai.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var stopped = await controller.Cancel(run.Value.Id, run.Revision, default);
        Assert.Equal("cancelled", stopped.Value.Phase);
        await ai.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("cancelled", (await step.WaitAsync(TimeSpan.FromSeconds(5))).Value.Phase);
        var saved = await controller.Get(run.Value.Id, default);
        Assert.Equal(stopped.Revision, saved.Revision);
        Assert.Equal(0, saved.Value.Calls);
        Assert.Empty(saved.Value.Ideas);
        await Assert.ThrowsAsync<ConcurrencyException>(() => controller.Cancel(run.Value.Id, run.Revision, default));
    }

    [Fact]
    public async Task StopInterruptsAutopilotWithoutCancellingItsWorkRun()
    {
        var store = new MemoryDocumentStore(); var ai = new BlockingAi();
        var factory = new FactoryService(store, ai, null!);
        var project = await factory.Create("App", "Brief", null, ["dotnet"], default);
        var work = new ProjectWorkflow(store, factory, ai);
        var pilot = new Autopilot(store, factory, new VerificationQueue(store, factory), work);
        await pilot.Start(project.Value.Id, 0, default, useTeamWorkflow: true);
        var tick = pilot.Tick(default);
        await ai.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await pilot.Stop(project.Value.Id, default);
        await ai.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await tick.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("stopped", (await pilot.Get(project.Value.Id, default))!.Value.Status);
        var run = Assert.Single(await work.Runs(project.Value.Id, default));
        Assert.Equal("brainstorm", run.Value.Phase);
        Assert.Equal(0, run.Value.Calls);
        Assert.Equal("running", (await pilot.Resume(project.Value.Id, default)).Status);
    }
}
