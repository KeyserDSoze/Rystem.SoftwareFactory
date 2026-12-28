using System.Security.Cryptography;

namespace Factory.Local;

public static class LocalPaths
{
    public static string ExecutableName(string platform) => platform == "win" ? "Factory.Local.exe" : "Factory.Local";

    public static bool IsWithin(string path, string parent)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(parent), Path.GetFullPath(path));
        return relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !Path.IsPathRooted(relative);
    }

    public static string Home()
    {
        var configured = Environment.GetEnvironmentVariable("FACTORY_LOCAL_HOME");
        if (!string.IsNullOrWhiteSpace(configured)) return Path.GetFullPath(configured);
        var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsWindows())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SoftwareFactory");
        if (OperatingSystem.IsMacOS())
            return Path.Combine(user, "Library", "Application Support", "SoftwareFactory");
        var data = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        return Path.Combine(string.IsNullOrWhiteSpace(data) ? Path.Combine(user, ".local", "share") : data, "software-factory");
    }

    public static string Platform => OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : OperatingSystem.IsLinux() ? "linux"
        : throw new PlatformNotSupportedException("Only Windows, macOS and Linux are supported.");
}

public static class LocalEnvironment
{
    private static readonly string[] Secrets = ["FACTORY_DB_PASSWORD", "FACTORY_ADMIN_TOKEN", "FACTORY_RUNNER_TOKEN",
        "FACTORY_GRAFANA_PASSWORD", "FACTORY_BROKER_PASSWORD", "FACTORY_REDIS_PASSWORD"];

    public static void Initialize(string template, string target)
    {
        if (File.Exists(target)) return;
        var lines = File.ReadAllLines(template);
        for (var i = 0; i < lines.Length; i++)
            if (Secrets.Any(key => lines[i] == key + "="))
                lines[i] += Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(target, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        using var writer = new StreamWriter(output);
        foreach (var line in lines) writer.WriteLine(line);
    }

    public static string Read(string path, string key, string fallback = "")
    {
        foreach (var line in File.ReadLines(path))
            if (line.StartsWith(key + "=", StringComparison.Ordinal))
                return line[(key.Length + 1)..].Trim().Trim('"', '\'');
        return fallback;
    }

    public static int Port(string path, string key, int fallback)
    {
        var value = Read(path, key, fallback.ToString());
        if (!int.TryParse(value, out var port) || port is < 1 or > 65535)
            throw new InvalidOperationException(key + " must be a valid TCP port.");
        return port;
    }
}
