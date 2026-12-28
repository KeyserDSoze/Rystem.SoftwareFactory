using Microsoft.Win32;
using System.Xml.Linq;

namespace Factory.Local;

internal static class Startup
{
    private static string User => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static string Name(bool worker) => worker ? "SoftwareFactoryWorker" : "SoftwareFactory";
    private static string Label(bool worker) => worker ? "dev.rystem.software-factory-worker" : "dev.rystem.software-factory";
    private static string MacFile(bool worker) => Path.Combine(User, "Library", "LaunchAgents", Label(worker) + ".plist");
    private static string Service(bool worker) => worker ? "software-factory-worker.service" : "software-factory.service";
    private static string LinuxFile(bool worker) => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? Path.Combine(User, ".config"), "systemd", "user", Service(worker));
    private static string DesktopFile(bool worker) => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? Path.Combine(User, ".config"), "autostart", Service(worker).Replace(".service", ".desktop"));

    internal static async Task Register(string executable, CancellationToken ct, bool worker = false)
    {
        var mode = worker ? "worker-run" : "run";
        if (OperatingSystem.IsWindows())
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            key.SetValue(Name(worker), "\"" + executable + "\" " + mode);
        }
        else if (OperatingSystem.IsMacOS())
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MacFile(worker))!);
            var plist = new XDocument(new XDeclaration("1.0", "UTF-8", null),
                new XDocumentType("plist", "-//Apple//DTD PLIST 1.0//EN", "http://www.apple.com/DTDs/PropertyList-1.0.dtd", null),
                new XElement("plist", new XAttribute("version", "1.0"), new XElement("dict",
                    new XElement("key", "Label"), new XElement("string", Label(worker)),
                    new XElement("key", "ProgramArguments"), new XElement("array", new XElement("string", executable), new XElement("string", mode)),
                    new XElement("key", "RunAtLoad"), new XElement("true"))));
            plist.Save(MacFile(worker));
        }
        else
        {
            var systemd = false;
            try { systemd = (await Commands.Run("systemctl", ["--user", "show-environment"], ct, timeout: TimeSpan.FromSeconds(5))).ExitCode == 0; }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or OperationCanceledException) { }
            if (systemd)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LinuxFile(worker))!);
                var quoted = executable.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("%", "%%");
                File.WriteAllText(LinuxFile(worker), "[Unit]\nDescription=Software Factory " + mode + "\n\n[Service]\nType=simple\nExecStart=\"" + quoted + "\" " + mode + "\nRestart=on-failure\nRestartSec=10\n\n[Install]\nWantedBy=default.target\n");
                await Commands.Require("systemctl", ["--user", "daemon-reload"], ct);
                await Commands.Require("systemctl", ["--user", "enable", Service(worker)], ct);
                if (File.Exists(DesktopFile(worker))) File.Delete(DesktopFile(worker));
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(DesktopFile(worker))!);
                var escaped = executable.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$").Replace("%", "%%");
                File.WriteAllText(DesktopFile(worker), "[Desktop Entry]\nType=Application\nName=Software Factory " + mode + "\nExec=\"" + escaped + "\" " + mode + "\nTerminal=false\n");
            }
        }
    }

    internal static async Task Remove(CancellationToken ct, bool worker = false)
    {
        if (OperatingSystem.IsWindows())
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            key?.DeleteValue(Name(worker), throwOnMissingValue: false);
        }
        else if (OperatingSystem.IsMacOS())
        {
            if (File.Exists(MacFile(worker))) File.Delete(MacFile(worker));
        }
        else
        {
            if (File.Exists(LinuxFile(worker)))
            {
                try { await Commands.Run("systemctl", ["--user", "disable", Service(worker)], ct); } catch (System.ComponentModel.Win32Exception) { }
                File.Delete(LinuxFile(worker));
                try { await Commands.Run("systemctl", ["--user", "daemon-reload"], ct); } catch (System.ComponentModel.Win32Exception) { }
            }
            if (File.Exists(DesktopFile(worker))) File.Delete(DesktopFile(worker));
        }
    }

    internal static async Task<bool> StartManaged(CancellationToken ct, bool worker = false)
    {
        if (OperatingSystem.IsLinux() && File.Exists(LinuxFile(worker)))
        {
            try { return (await Commands.Run("systemctl", ["--user", "start", Service(worker)], ct, timeout: TimeSpan.FromSeconds(10))).ExitCode == 0; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }
        if (OperatingSystem.IsMacOS() && File.Exists(MacFile(worker)))
        {
            var uid = (await Commands.Run("id", ["-u"], ct)).Output.Trim();
            var domain = "gui/" + uid;
            await Commands.Run("launchctl", ["bootout", domain, MacFile(worker)], ct);
            await Commands.Require("launchctl", ["bootstrap", domain, MacFile(worker)], ct);
            return true;
        }
        return false;
    }

    internal static async Task StopManaged(CancellationToken ct, bool worker = false)
    {
        if (OperatingSystem.IsMacOS() && File.Exists(MacFile(worker)))
        {
            var uid = (await Commands.Run("id", ["-u"], ct)).Output.Trim();
            await Commands.Run("launchctl", ["bootout", "gui/" + uid, MacFile(worker)], ct);
        }
        if (OperatingSystem.IsLinux() && File.Exists(LinuxFile(worker)))
        {
            try { await Commands.Run("systemctl", ["--user", "stop", Service(worker)], ct, timeout: TimeSpan.FromSeconds(45)); }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }
}
