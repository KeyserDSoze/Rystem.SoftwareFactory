using System.Net.Http.Json;
using System.Text.Json;

namespace Factory.Local;

internal sealed class LocalStack(string home, string bundle)
{
    internal string State => Path.Combine(home, "state");
    internal string EnvFile => Path.Combine(State, ".env");
    internal string Stack => Path.Combine(bundle, "stack");
    internal string LogFile => Path.Combine(State, "supervisor.log");
    internal string StopFile => Path.Combine(State, "stop");
    internal string LockFile => Path.Combine(State, "supervisor.lock");
    internal string Url => "http://127.0.0.1:" + LocalEnvironment.Port(EnvFile, "WEB_PORT", 5173);

    internal void Initialize()
    {
        Directory.CreateDirectory(State);
        LocalEnvironment.Initialize(Path.Combine(Stack, ".env.example"), EnvFile);
    }

    internal void Log(string message)
    {
        Directory.CreateDirectory(State);
        File.AppendAllText(LogFile, DateTimeOffset.UtcNow.ToString("O") + " " + message + Environment.NewLine);
    }

    internal Task<CommandResult> Docker(IEnumerable<string> args, CancellationToken ct, TimeSpan? timeout = null) =>
        Commands.Run("docker", args, ct, Stack, timeout);

    internal Task Compose(string[] args, CancellationToken ct, TimeSpan? timeout = null) =>
        Commands.Require("docker", ["compose", "--project-name", "software-factory-local", "--env-file", EnvFile,
            "-f", Path.Combine(Stack, "compose.yaml"), .. args], ct, Stack, timeout);

    internal async Task Start(CancellationToken ct)
    {
        Initialize();
        Log("Checking Docker and Compose.");
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await Commands.Require("docker", ["info"], ct, Stack, TimeSpan.FromSeconds(15));
                await Commands.Require("docker", ["compose", "version"], ct, Stack, TimeSpan.FromSeconds(15));
                break;
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or OperationCanceledException)
            {
                ct.ThrowIfCancellationRequested();
                if (attempt >= 11) throw new InvalidOperationException("Docker or Compose is unavailable. Start Docker and check the installation.");
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
        var stamp = Path.Combine(State, "built-bundle");
        var rebuild = !File.Exists(stamp) || File.ReadAllText(stamp) != bundle;
        var image = await Docker(["image", "inspect", "software-factory-runner:local"], ct);
        if (image.ExitCode != 0 || rebuild)
        {
            Log("Building verification image.");
            await Commands.Require("docker", ["build", "-f", "docker/runner.Dockerfile", "-t", "software-factory-runner:local", "."],
                ct, Stack, TimeSpan.FromMinutes(45));
        }
        foreach (var tag in new[] { "software-factory-api:local", "software-factory-web:local" })
            if ((await Docker(["image", "inspect", tag], ct)).ExitCode != 0) rebuild = true;
        Log("Starting Compose.");
        await Compose(rebuild ? ["up", "--build", "-d", "--wait", "--wait-timeout", "300"] :
            ["up", "-d", "--wait", "--wait-timeout", "300"], ct, TimeSpan.FromMinutes(45));
        File.WriteAllText(stamp, bundle);
        Log("Compose is ready.");
    }

    internal async Task Run(CancellationToken ct)
    {
        Initialize();
        using var locked = new FileStream(LockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        if (File.Exists(StopFile)) File.Delete(StopFile);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var watch = Task.Run(async () => {
            while (!stop.IsCancellationRequested)
            {
                if (File.Exists(StopFile)) { stop.Cancel(); return; }
                try { await Task.Delay(1000, stop.Token); } catch (OperationCanceledException) { return; }
            }
        }, CancellationToken.None);
        try
        {
            await Start(stop.Token);
            await new ManagedWorker(this).Serve(stop.Token);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Log("Supervisor failed: " + ex.Message);
            throw;
        }
        finally
        {
            stop.Cancel();
            await watch;
            Log("Supervisor stopped.");
        }
    }

    internal async Task Stop(CancellationToken ct)
    {
        Initialize();
        File.WriteAllText(StopFile, "");
        for (var i = 0; i < 50; i++)
        {
            try
            {
                using var free = new FileStream(LockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                await Compose(["down"], ct, TimeSpan.FromMinutes(5));
                return;
            }
            catch (IOException) { await Task.Delay(1000, ct); }
        }
        throw new InvalidOperationException("Supervisor did not stop in time. Check the local log.");
    }
}
