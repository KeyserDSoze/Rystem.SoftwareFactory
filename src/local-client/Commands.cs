using System.Diagnostics;
using System.Text;

namespace Factory.Local;

internal sealed record CommandResult(int ExitCode, string Output, string Error);

internal static class Commands
{
    internal static async Task<CommandResult> Run(string executable, IEnumerable<string> arguments,
        CancellationToken ct, string? directory = null, TimeSpan? timeout = null)
    {
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo(executable) {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            CreateNoWindow = true
        };
        if (!OperatingSystem.IsWindows())
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var path = Environment.GetEnvironmentVariable("PATH") ?? "";
            process.StartInfo.Environment["PATH"] = string.Join(Path.PathSeparator,
                path, Path.Combine(home, ".docker", "bin"), "/usr/local/bin", "/opt/homebrew/bin", "/usr/bin", "/bin", "/usr/sbin", "/sbin");
            if (!executable.Contains('/'))
                process.StartInfo.FileName = process.StartInfo.Environment["PATH"]!.Split(Path.PathSeparator)
                    .Select(p => Path.Combine(p, executable)).FirstOrDefault(File.Exists) ?? executable;
        }
        if (directory is not null) process.StartInfo.WorkingDirectory = directory;
        foreach (var arg in arguments) process.StartInfo.ArgumentList.Add(arg);
        if (!process.Start()) throw new InvalidOperationException("Could not start " + executable);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (timeout is not null) limit.CancelAfter(timeout.Value);
        var stdout = process.StandardOutput.ReadToEndAsync(limit.Token);
        var stderr = process.StandardError.ReadToEndAsync(limit.Token);
        try
        {
            await process.WaitForExitAsync(limit.Token);
            return new(process.ExitCode, await stdout, await stderr);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw;
        }
    }

    internal static async Task Require(string executable, IEnumerable<string> args, CancellationToken ct,
        string? directory = null, TimeSpan? timeout = null)
    {
        var result = await Run(executable, args, ct, directory, timeout);
        if (result.ExitCode != 0) throw new InvalidOperationException(executable + " failed with exit code " + result.ExitCode + ".");
    }

    internal static void Spawn(string executable, params string[] args)
    {
        var info = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        Process.Start(info)?.Dispose();
    }

    internal static void Open(string url)
    {
        if (OperatingSystem.IsWindows())
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
        else Spawn(OperatingSystem.IsMacOS() ? "open" : "xdg-open", url);
    }
}
