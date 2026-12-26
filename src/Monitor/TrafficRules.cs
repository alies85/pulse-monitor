using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Threading;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI;
using F = System.Windows.Forms;
using Windows.UI.Notifications;
using Windows.Foundation;
using Windows.UI;
using Microsoft.UI.Dispatching;
using Path = System.IO.Path;
namespace PulseDesk;

partial class MonitorWindow
{
    static bool Safe(string path) => path != null && Engine.Elevated && path.IndexOfAny(new[] { '*', '?', '[', ']', '%' }) < 0 && System.IO.Path.IsPathFullyQualified(path) && !path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase) && !path.Contains("arman-vpn", StringComparison.OrdinalIgnoreCase) && path != Environment.ProcessPath && System.IO.File.Exists(path);
    static dynamic Rules() => ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"))).Rules;
    void Recover()
    {
        if (!Engine.Elevated)
            return;
        try
        {
            var old = new List<string>();
            foreach (dynamic r in Rules())
                if (r.Description == "PulseNet temporary outbound block v1" && r.Name.StartsWith("PulseNet-") && Guid.TryParse(((string)r.Name).Substring(9), out _))
                    old.Add((string)r.Name);
            foreach (var id in old)
                Rules().Remove(id);
        }
        catch { error.Text = "Unable to check previous firewall rules."; }
    }

    async void Manage(string path)
    {
        if (editing || !Safe(path))
            return;
        if (rules.Values.Any(x => x.path == path))
        {
            error.Text = "Resume this app before changing its rule.";
            return;
        }
        editing = true;
        try
        {
            var mode = new ComboBox { Items = { "Pause outbound traffic", "Limit upload speed" }, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
            var speed = new NumberBox { Header = "Upload limit (Mbps)", Minimum = .1, Maximum = 10000, Value = 1, Visibility = Visibility.Collapsed };
            mode.SelectionChanged += (s, e) => speed.Visibility = mode.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            var duration = new ComboBox { Header = "Duration", Items = { "Until I resume", "5 minutes", "15 minutes", "30 minutes", "1 hour" }, SelectedIndex = 1, HorizontalAlignment = HorizontalAlignment.Stretch };
            var dialog = new ContentDialog { XamlRoot = Content.XamlRoot, Title = Path.GetFileName(path), Content = S(Note(path), mode, speed, duration, Note("Applies to every instance of this executable, including LAN traffic. Existing connections and local proxies may bypass rules. Exit normally to remove rules.")), PrimaryButtonText = "Apply", CloseButtonText = "Cancel" };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                return;
            var end = duration.SelectedIndex == 0 ? DateTime.MaxValue : DateTime.Now.AddMinutes(new[] { 0, 5, 15, 30, 60 }[duration.SelectedIndex]);
            if (mode.SelectedIndex == 1)
            {
                if (!double.IsFinite(speed.Value))
                {
                    error.Text = "Enter a valid upload limit.";
                    return;
                }
                string cid = "PulseCap-" + Guid.NewGuid();
                long cap = (long)(speed.Value * 1000000);
                if (!Qos(cid, path, cap))
                {
                    error.Text = "Windows could not create this QoS policy. Check administrator access and NetQos.";
                    return;
                }
                rules[cid] = (path, end);
                error.Text = Path.GetFileName(path) + " upload policy applied at " + speed.Value + " Mbps.";
                return;
            }
            string id = "PulseNet-" + Guid.NewGuid();
            dynamic r = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule"));
            r.Name = id;
            r.Description = "PulseNet temporary outbound block v1";
            r.ApplicationName = path;
            r.Direction = 2;
            r.Action = 0;
            r.Profiles = int.MaxValue;
            r.Enabled = true;
            Rules().Add(r);
            rules[id] = (path, end);
        }
        catch (Exception ex) { error.Text = "Rule failed. " + ex.GetType().Name; }
        finally { editing = false; Refresh(); }
    }
    static bool Qos(string id, string path = null, long bits = 0)
    {
        string script = "$ErrorActionPreference='Stop';Import-Module NetQos;" + (path != null ? "New-NetQosPolicy -Name $env:PULSE_ID -PolicyStore ActiveStore -AppPathNameMatchCondition $env:PULSE_PATH -ThrottleRateActionBitsPerSecond ([uint64]$env:PULSE_RATE) -NetworkProfile All -Confirm:$false | Out-Null" : "Remove-NetQosPolicy -Name $env:PULSE_ID -PolicyStore ActiveStore -Confirm:$false");
        var p = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), "-NoLogo -NonInteractive -NoProfile -EncodedCommand " + Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script))) { UseShellExecute = false, CreateNoWindow = true };
        p.Environment["PULSE_ID"] = id;
        p.Environment["PULSE_PATH"] = path ?? "";
        p.Environment["PULSE_RATE"] = bits.ToString();
        using var proc = Process.Start(p);
        proc.WaitForExit();
        return proc.ExitCode == 0;
    }
    void Release(string id)
    {
        try
        {
            if (id.StartsWith("PulseCap-"))
            {
                if (!Qos(id))
                    throw new Exception();
            }
            else
                Rules().Remove(id);
            rules.Remove(id);
        }
        catch { error.Text = "Could not remove " + id; if (rules.TryGetValue(id, out var v)) rules[id] = (v.path, DateTime.MaxValue); }
    }
}
