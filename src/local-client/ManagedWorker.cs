using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Factory.Local;

internal sealed class ManagedWorker(LocalStack stack)
{
    private sealed record Job(Guid Id, Guid Lease, string Phase);
    private sealed record Result(bool Passed, bool ExpectedFailure, string Summary, bool InfrastructureError);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal async Task Serve(CancellationToken ct)
    {
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) {
            BaseAddress = new Uri("http://127.0.0.1:" + LocalEnvironment.Port(stack.EnvFile, "API_PORT", 8080) + "/"),
            Timeout = TimeSpan.FromSeconds(60)
        };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", LocalEnvironment.Read(stack.EnvFile, "FACTORY_RUNNER_TOKEN"));
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var claim = await http.PostAsJsonAsync("api/runner/jobs/claim", new { capabilities = new[] { "dotnet", "react" } }, ct);
                claim.EnsureSuccessStatusCode();
                if (claim.StatusCode == HttpStatusCode.NoContent) { await Task.Delay(5000, ct); continue; }
                var job = await claim.Content.ReadFromJsonAsync<Job>(Json, ct) ?? throw new InvalidOperationException("Invalid job.");
                Result result;
                try { result = await Verify(http, job, ct); }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    result = new(false, false, "Local verification infrastructure failed (" + ex.GetType().Name + "). See the supervisor log.", true);
                    stack.Log("Verification infrastructure failure: " + ex.GetType().Name);
                }
                using var complete = await http.PostAsJsonAsync($"api/runner/jobs/{job.Id}/complete", new {
                    lease = job.Lease, result.Passed, result.ExpectedFailure, result.Summary, result.InfrastructureError
                }, ct);
                complete.EnsureSuccessStatusCode();
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                stack.Log("Worker request failed: " + ex.GetType().Name);
                await Task.Delay(5000, ct);
            }
        }
    }

    private async Task<Result> Verify(HttpClient http, Job job, CancellationToken ct)
    {
        if (job.Phase is not ("red" or "green")) throw new InvalidOperationException("Invalid phase.");
        using var response = await http.GetAsync($"api/runner/jobs/{job.Id}/archive?lease={job.Lease}",
            HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        const int maxBytes = 100_000_000;
        if (response.Content.Headers.ContentLength > maxBytes) throw new InvalidOperationException("Archive too large.");
        var file = Path.Combine(stack.State, "verify-" + Guid.NewGuid().ToString("N") + ".zip");
        var name = "factory-verify-" + Guid.NewGuid().ToString("N");
        try
        {
            await using (var input = await response.Content.ReadAsStreamAsync(ct))
            await using (var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                int read;
                long total = 0;
                while ((read = await input.ReadAsync(buffer, ct)) > 0)
                {
                    total += read;
                    if (total > maxBytes) throw new InvalidOperationException("Archive too large.");
                    await output.WriteAsync(buffer.AsMemory(0, read), ct);
                }
            }
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
            var result = await stack.Docker(["run", "--rm", "--name", name, "--network", "none", "--read-only",
                "--cap-drop", "ALL", "--security-opt", "no-new-privileges", "--pids-limit", "256", "--memory", "4g", "--cpus", "2",
                "--tmpfs", "/work:rw,exec,size=3g,mode=1777", "--tmpfs", "/tmp:rw,exec,size=3g,mode=1777",
                "--mount", "type=bind,source=" + file + ",target=/input/project.zip,readonly",
                "software-factory-runner:local", job.Phase], ct, TimeSpan.FromMinutes(20));
            if (result.ExitCode != 0) throw new InvalidOperationException("Container failed.");
            using var json = JsonDocument.Parse(result.Output);
            var root = json.RootElement;
            var summary = root.GetProperty("summary").GetString() ?? "No test summary.";
            return new(root.GetProperty("passed").GetBoolean(), root.GetProperty("expectedFailure").GetBoolean(),
                summary[..Math.Min(summary.Length, 25000)], root.GetProperty("infrastructureError").GetBoolean());
        }
        finally
        {
            try { await stack.Docker(["rm", "-f", name], CancellationToken.None, TimeSpan.FromSeconds(20)); }
            catch (Exception) { stack.Log("Could not remove verification container " + name); }
            if (File.Exists(file)) File.Delete(file);
        }
    }
}
