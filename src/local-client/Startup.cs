using Microsoft.Win32;
using System.Security;
using System.Xml.Linq;

namespace Factory.Local;

internal static class Startup
{
    private const string Name = "SoftwareFactory";
    private static string User => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static string MacFile => Path.Combine(User, "Library", "LaunchAgents", "dev.rystem.software-factory.plist");
    private static string LinuxFile => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? Path.Combine(User, ".config"),
        "systemd", "user", "software-factory.service");
    private static string DesktopFile => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? Path.Combine(User, ".config"),
        "autostart", "software-factory.desktop");

    internal static async Task Register(string executable, CancellationToken ct)
    {
        if (OperatingSystem.IsWindows())
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            key.SetValue(Name, "\"" + executable + "\" run");
        }
        else if (OperatingSystem.IsMacOS())
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MacFile)!);
            var plist = new XDocument(new XDeclaration("1.0", "UTF-8", null),
                new XDocumentType("plist", "-//Apple//DTD PLIST 1.0//EN", "http://www.apple.com/DTDs/PropertyList-1.0.dtd", null),
                new XElement("plist", new XAttribute("version", "1.0"), new XElement("dict",
                    new XElement("key", "Label"), new XElement("string", "dev.rystem.software-factory"),
                    new XElement("key", "ProgramArguments"), new XElement("array", new XElement("string", executable), new XElement("string", "run")),
                    new XElement("key", "RunAtLoad"), new XElement("true"))));
            plist.Save(MacFile);
            // The supervisor is started separately. launchd loads this agent at the next login.
        }
        else
        {
            var systemd = false;
            try { systemd = (await Commands.Run("systemctl", ["--user", "show-environment"], ct, timeout: TimeSpan.FromSeconds(5))).ExitCode == 0; }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or OperationCanceledException) { }
            if (systemd)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LinuxFile)!);
                var quoted = executable.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("%", "%%");
                File.WriteAllText(LinuxFile, "[Unit]\nDescription=Software Factory local supervisor\n\n[Service]\nType=simple\nExecStart=\"" + quoted + "\" run\nRestart=on-failure\nRestartSec=10\n\n[Install]\nWantedBy=default.target\n");
                await Commands.Require("systemctl", ["--user", "daemon-reload"], ct);
                await Commands.Require("systemctl", ["--user", "enable", "software-factory.service"], ct);
                if (File.Exists(DesktopFile)) File.Delete(DesktopFile);
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(DesktopFile)!);
                var escaped = executable.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$").Replace("%", "%%");
                File.WriteAllText(DesktopFile, "[Desktop Entry]\nType=Application\nName=Software Factory\nExec=\"" + escaped + "\" run\nTerminal=false\n");
            }
        }
    }

    internal static async Task Remove(CancellationToken ct)
    {
        if (OperatingSystem.IsWindows())
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            key?.DeleteValue(Name, throwOnMissingValue: false);
        }
        else if (OperatingSystem.IsMacOS())
        {
            if (File.Exists(MacFile)) File.Delete(MacFile);
        }
        else
        {
            if (File.Exists(LinuxFile))
            {
                try { await Commands.Run("systemctl", ["--user", "disable", "software-factory.service"], ct); } catch (System.ComponentModel.Win32Exception) { }
                File.Delete(LinuxFile);
                try { await Commands.Run("systemctl", ["--user", "daemon-reload"], ct); } catch (System.ComponentModel.Win32Exception) { }
            }
            if (File.Exists(DesktopFile)) File.Delete(DesktopFile);
        }
    }

    internal static async Task<bool> StartManaged(CancellationToken ct)
    {
        if (OperatingSystem.IsLinux() && File.Exists(LinuxFile))
        {
            try { return (await Commands.Run("systemctl", ["--user", "start", "software-factory.service"], ct, timeout: TimeSpan.FromSeconds(10))).ExitCode == 0; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }
        if (OperatingSystem.IsMacOS() && File.Exists(MacFile))
        {
            var uid = (await Commands.Run("id", ["-u"], ct)).Output.Trim();
            var domain = "gui/" + uid;
            await Commands.Run("launchctl", ["bootout", domain, MacFile], ct);
            await Commands.Require("launchctl", ["bootstrap", domain, MacFile], ct);
            return true;
        }
        return false;
    }

    internal static async Task StopManaged(CancellationToken ct)
    {
        if (OperatingSystem.IsMacOS() && File.Exists(MacFile))
        {
            var uid = (await Commands.Run("id", ["-u"], ct)).Output.Trim();
            await Commands.Run("launchctl", ["bootout", "gui/" + uid, MacFile], ct);
        }
        if (OperatingSystem.IsLinux() && File.Exists(LinuxFile))
        {
            try { await Commands.Run("systemctl", ["--user", "stop", "software-factory.service"], ct, timeout: TimeSpan.FromSeconds(45)); }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }
}
