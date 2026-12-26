using System;
using System.Windows.Forms;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using Microsoft.Win32;
using System.Reflection;
class Setup
{
    [STAThread]
    static void Main(string[] a)
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Pulse Monitor");
        var exe = Path.Combine(dir, "PulseMonitor.exe");
        var link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Pulse Monitor.lnk");
        var appId = @"Software\Classes\AppUserModelId\PulseMonitor.Desktop";
        var uninstall = Path.Combine(dir, "PulseSetup.exe");
        var key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PulseMonitorWinUI";
        try
        {
            // Verify the embedded payload without installing or changing user settings.
            if (a.Length == 1 && a[0] == "--verify")
            {
                using var archive = new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("app"));
                foreach (var name in new[] { "PulseMonitor.exe", "PulseMonitor.dll", "PulseMonitor.pri", "App.xbf", "Pulse.ico", "Pulse.png" })
                    if (archive.GetEntry(name) is not { Length: > 0 })
                        throw new InvalidDataException(name);
                foreach (var entry in archive.Entries)
                {
                    using var stream = entry.Open();
                    stream.CopyTo(Stream.Null);
                }
                return;
            }
            if (a.Length > 0 && a[0] == "/remove")
            {
                if (MessageBox.Show("Remove Pulse Monitor? Your usage history will be kept.", "Pulse", MessageBoxButtons.YesNo) != DialogResult.Yes)
                    return;
                if (Process.GetProcessesByName("PulseMonitor").Length > 0)
                    throw new Exception("Close Pulse Monitor before removing.");
                using (var z = new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("app")))
                {
                    foreach (var f in z.Entries)
                    {
                        if (f.Name != "")
                            File.Delete(Path.Combine(dir, f.FullName));
                    }
                }
                Registry.CurrentUser.DeleteSubKeyTree(appId, false);
                File.Delete(link);
                Registry.CurrentUser.DeleteSubKey(key, false);
                return;
            }
            if (Process.GetProcessesByName("PulseMonitor").Length > 0)
                throw new Exception("Close Pulse Monitor before updating.");
            Directory.CreateDirectory(dir);
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app"))
                ZipFile.ExtractToDirectory(s, dir, true);
            if (!Environment.ProcessPath.Equals(uninstall, StringComparison.OrdinalIgnoreCase))
                File.Copy(Environment.ProcessPath, uninstall, true);
            using (var reg = Registry.CurrentUser.CreateSubKey(appId))
            {
                reg.SetValue("DisplayName", "Pulse Monitor");
                reg.SetValue("IconUri", Path.Combine(dir, "Pulse.png"));
            }
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic l = shell.CreateShortcut(link);
            l.TargetPath = exe;
            l.WorkingDirectory = dir;
            l.Description = "Pulse Network Monitor";
            l.Save();
            using var k = Registry.CurrentUser.CreateSubKey(key);
            k.SetValue("DisplayName", "Pulse Monitor");
            k.SetValue("DisplayIcon", exe);
            k.SetValue("DisplayVersion", Application.ProductVersion.Split('+')[0]);
            k.SetValue("UninstallString", "\"" + uninstall + "\" /remove");
            if (a.Length == 0)
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = dir });
        }
        catch (Exception ex) { if (a.Length == 0) MessageBox.Show(ex.Message, "Pulse Setup"); Environment.ExitCode = 1; }
    }
}
