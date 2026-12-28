using Factory.Local;
using System.ComponentModel;

var ct = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; ct.Cancel(); };
var home = LocalPaths.Home();
var pointer = Path.Combine(home, "current");
var source = Environment.GetEnvironmentVariable("FACTORY_LOCAL_BUNDLE")
    ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
var command = args.FirstOrDefault() ?? "help";

static bool Running(string home)
{
    var file = Path.Combine(home, "state", "supervisor.lock");
    if (!File.Exists(file)) return false;
    try { using var free = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None); return false; }
    catch (IOException) { return true; }
}
static async Task SignalStop(string home, CancellationToken token)
{
    if (!Running(home)) return;
    File.WriteAllText(Path.Combine(home, "state", "stop"), "");
    for (var i = 0; i < 50 && Running(home); i++) await Task.Delay(1000, token);
    if (Running(home)) throw new InvalidOperationException("Supervisor is still stopping.");
}
static void CopyBundle(string source, string destination)
{
    if (LocalPaths.IsWithin(destination, source)) throw new InvalidOperationException("Installation must be outside the source bundle.");
    Directory.CreateDirectory(destination);
    foreach (var dir in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
    {
        if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("Bundle contains a link.");
        Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, dir)));
    }
    foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
    {
        if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("Bundle contains a link.");
        var target = Path.Combine(destination, Path.GetRelativePath(source, file));
        File.Copy(file, target, overwrite: false);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(target, File.GetUnixFileMode(file));
    }
}

try
{
    var platform = LocalPaths.Platform;
    if (command == "help")
    {
        Console.WriteLine("Factory.Local install [--allow-pages] [--no-autostart] | start | run | stop | status | open | config | uninstall | worker [--allow-insecure-http] | worker-install [--allow-insecure-http] | worker-run | worker-uninstall");
        return 0;
    }
    if (command is "worker" or "worker-install" or "worker-run")
    {
        if (args.Skip(1).Any(a => a != "--allow-insecure-http") || (command == "worker-run" && args.Length > 1))
            throw new InvalidOperationException("Unknown worker option.");
        var config = command == "worker-run" ? WorkerConfiguration.Load(home) :
            new WorkerConfiguration(Environment.GetEnvironmentVariable("FACTORY_WORKER_URL") ?? "",
                Environment.GetEnvironmentVariable("FACTORY_WORKER_TOKEN") ?? "", args.Contains("--allow-insecure-http"));
        var endpoint = WorkerEndpoint.Parse(config.Url, config.AllowInsecureHttp);
        if (string.IsNullOrWhiteSpace(config.Token) || !config.Token.StartsWith("sfw_", StringComparison.Ordinal))
            throw new InvalidOperationException("Set FACTORY_WORKER_TOKEN to the registered worker credential.");
        if (endpoint.Scheme == "http" && !endpoint.IsLoopback)
            Console.Error.WriteLine("Warning: HTTP exposes credentials and code to the network.");
        if (command == "worker-install")
        {
            var version = File.ReadAllText(Path.Combine(source, "bundle-version.txt")).Trim();
            if (version.Length == 0 || version.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-')) || version is "." or "..")
                throw new InvalidOperationException("Invalid bundle version.");
            var destination = Path.Combine(WorkerConfiguration.DirectoryPath(home), "releases", version);
            var executable = Path.Combine(destination, "client", LocalPaths.ExecutableName(platform));
            if (!File.Exists(Path.Combine(source, "stack", "docker", "runner.Dockerfile")))
                throw new InvalidOperationException("Use a complete release bundle.");
            if (!Directory.Exists(destination)) CopyBundle(source, destination);
            if (!File.Exists(executable)) throw new InvalidOperationException("Worker executable missing.");
            await Startup.StopManaged(ct.Token, worker: true);
            config.Save(home);
            await Startup.Register(executable, ct.Token, worker: true);
            if (!await Startup.StartManaged(ct.Token, worker: true)) Commands.Spawn(executable, "worker-run");
            Console.WriteLine("Worker installed for this user.");
            return 0;
        }
        var worker = new ManagedWorker(new LocalStack(Path.Combine(WorkerConfiguration.DirectoryPath(home), "runtime"), source), endpoint, config.Token);
        await worker.Prepare(ct.Token);
        Console.WriteLine("Worker ready. Press Ctrl+C to stop.");
        await worker.Serve(ct.Token);
        return 0;
    }
    if (command == "worker-uninstall")
    {
        await Startup.StopManaged(ct.Token, worker: true);
        await Startup.Remove(ct.Token, worker: true);
        if (File.Exists(WorkerConfiguration.FilePath(home))) File.Delete(WorkerConfiguration.FilePath(home));
        Console.WriteLine("Worker startup and credential removed. Stop any manually started worker.");
        return 0;
    }
    if (command == "install")
    {
        if (args.Skip(1).Any(a => a is not ("--allow-pages" or "--no-autostart")))
            throw new InvalidOperationException("Unknown install option.");
        var version = File.ReadAllText(Path.Combine(source, "bundle-version.txt")).Trim();
        if (version.Length == 0 || version.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-')) || version is "." or "..")
            throw new InvalidOperationException("Invalid bundle version.");
        var destination = Path.Combine(home, "releases", version);
        var executable = Path.Combine(destination, "client", LocalPaths.ExecutableName(platform));
        if (!File.Exists(Path.Combine(source, "stack", "compose.yaml"))) throw new InvalidOperationException("Invalid bundle.");
        Directory.CreateDirectory(home);
        if (!Directory.Exists(destination))
        {
            var staging = destination + ".install-" + Guid.NewGuid().ToString("N");
            try
            {
                CopyBundle(source, staging);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                Directory.Move(staging, destination);
            }
            finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
        }
        if (!File.Exists(executable)) throw new InvalidOperationException("Bundle does not contain the client executable.");
        await SignalStop(home, ct.Token);
        var stack = new LocalStack(home, destination);
        stack.Initialize();
        if (args.Contains("--allow-pages"))
        {
            var env = File.ReadAllText(stack.EnvFile);
            var lines = File.ReadAllLines(stack.EnvFile).Select(l => l.StartsWith("FACTORY_PAGES_ORIGIN=", StringComparison.Ordinal)
                ? "FACTORY_PAGES_ORIGIN=https://keyserdsoze.github.io" : l);
            if (!env.Contains("FACTORY_PAGES_ORIGIN=", StringComparison.Ordinal)) throw new InvalidOperationException("Missing Pages setting.");
            File.WriteAllLines(stack.EnvFile, lines);
        }
        if (!args.Contains("--no-autostart")) await Startup.Register(executable, ct.Token);
        else await Startup.Remove(ct.Token);
        File.WriteAllText(pointer, destination);
        Console.WriteLine("Installed " + version + ". Starting services. Logs are in " + stack.State);
        if (!await Startup.StartManaged(ct.Token)) Commands.Spawn(executable, "run");
        return 0;
    }
    var bundle = command == "run" && !File.Exists(pointer) ? source :
        File.Exists(pointer) ? File.ReadAllText(pointer).Trim() : throw new InvalidOperationException("Install Software Factory first.");
    var local = new LocalStack(home, bundle);
    var installed = Path.Combine(bundle, "client", LocalPaths.ExecutableName(platform));
    switch (command)
    {
        case "run":
            if (Running(home)) return 0;
            await local.Run(ct.Token);
            break;
        case "start":
            if (!Running(home) && !await Startup.StartManaged(ct.Token)) Commands.Spawn(installed, "run");
            Console.WriteLine("Starting Software Factory. Check status and the supervisor log.");
            break;
        case "stop":
            await SignalStop(home, ct.Token);
            await Startup.StopManaged(ct.Token);
            await local.Stop(ct.Token);
            Console.WriteLine("Services stopped. Database volume retained.");
            break;
        case "status":
            Console.WriteLine(Running(home) ? "Supervisor running or starting." : "Supervisor stopped.");
            Console.WriteLine("Workspace: " + local.Url);
            Console.WriteLine("Logs: " + local.LogFile);
            break;
        case "open":
            if (!Running(home)) throw new InvalidOperationException("Start Software Factory first.");
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) })
            {
                try
                {
                    using var health = await http.GetAsync(local.Url + "/health", ct.Token);
                    if (!health.IsSuccessStatusCode) throw new InvalidOperationException("Workspace is still starting. Check status and logs.");
                }
                catch (HttpRequestException) { throw new InvalidOperationException("Workspace is still starting. Check status and logs."); }
            }
            var token = LocalEnvironment.Read(local.EnvFile, "FACTORY_ADMIN_TOKEN");
            Commands.Open(local.Url + "/#factory-connect=" + Uri.EscapeDataString(token));
            break;
        case "config":
            Console.WriteLine(local.EnvFile);
            break;
        case "uninstall":
            await SignalStop(home, ct.Token);
            await Startup.StopManaged(ct.Token);
            await local.Stop(ct.Token);
            await Startup.Remove(ct.Token);
            File.Delete(pointer);
            Console.WriteLine("Startup removed. Configuration, database volume and installed files were retained in " + home);
            break;
        default: throw new InvalidOperationException("Unknown command. Run with help.");
    }
    return 0;
}
catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or
    Win32Exception or OperationCanceledException or PlatformNotSupportedException or System.Text.Json.JsonException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
