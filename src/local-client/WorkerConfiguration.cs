using System.Text.Json;

namespace Factory.Local;

internal sealed record WorkerConfiguration(string Url, string Token, bool AllowInsecureHttp)
{
    internal static string DirectoryPath(string home) => Path.Combine(home, "remote-worker");
    internal static string FilePath(string home) => Path.Combine(DirectoryPath(home), "connection.json");

    internal void Save(string home)
    {
        var directory = DirectoryPath(home);
        Directory.CreateDirectory(directory);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var temp = FilePath(home) + "." + Guid.NewGuid().ToString("N");
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var stream = new FileStream(temp, options)) JsonSerializer.Serialize(stream, this);
            File.Move(temp, FilePath(home), true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    internal static WorkerConfiguration Load(string home) =>
        JsonSerializer.Deserialize<WorkerConfiguration>(File.ReadAllText(FilePath(home)))
        ?? throw new InvalidOperationException("Invalid worker configuration.");
}
