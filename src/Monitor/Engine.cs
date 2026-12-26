using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Security.Principal;
using Microsoft.Diagnostics.Tracing.Session;
using Microsoft.Diagnostics.Tracing.Parsers;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace PulseDesk;

public class Engine
{
    public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PulseNet");
    public static string FileName => Path.Combine(Dir, "usage.json");
    public static bool Elevated => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    public LogData DB = new();
    static JsonSerializerOptions opts = new() { IncludeFields = true, IgnoreReadOnlyProperties = true };
    public Day Today
    {
        get
        {
            string d = DateTime.Now.ToString("yyyy-MM-dd");
            return DB.Days.TryGetValue(d, out var v) ? v : DB.Days[d] = new();
        }
    }
    public string Status = "Device only", Adapter = "—", Problem = "";
    public bool Active;
    public Action<string> Notice;
    public Engine()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            if (File.Exists(FileName))
                DB = JsonSerializer.Deserialize<LogData>(File.ReadAllText(FileName), opts) ?? new();
        }
        catch { Problem = "Unable to load history"; if (File.Exists(FileName)) File.Copy(FileName, FileName + DateTime.Now.Ticks + ".bak"); }
    }
    public void Save()
    {
        try
        {
            foreach (var k in DB.Days.Keys.OrderDescending().Skip(90).ToList())
                DB.Days.Remove(k);
            File.WriteAllText(FileName + ".tmp", JsonSerializer.Serialize(DB, opts));
            File.Move(FileName + ".tmp", FileName, true);
        }
        catch { Problem = "Unable to save history"; }
    }
    TraceEventSession session;
    Dictionary<int, Meter> pending = new();
    object gate = new();
    public static bool Relay(string a) => Regex.IsMatch(a, @"^(arman-vpn(?:-core|-tun)?|aether)$", RegexOptions.IgnoreCase);
    void Hit(int pid, int n, IPAddress addr, bool down, int sp, int dp)
    {
        if (n <= 0 || (IPAddress.IsLoopback(addr) && sp != 10810 && dp != 10810))
            return;
        lock (gate)
        {
            if (!pending.TryGetValue(pid, out var m))
                pending[pid] = m = new();
            m.Add(down ? n : 0, down ? 0 : n);
        }
    }
    public void Start()
    {
        if (!Elevated)
            return;
        Status = "Starting";
        Task.Run(() =>
        {
            try
            {
                using var s = new TraceEventSession("PulseNet-" + Environment.ProcessId);
                session = s;
                s.EnableKernelProvider(KernelTraceEventParser.Keywords.NetworkTCPIP);
                var k = s.Source.Kernel;
                k.TcpIpRecv += e => Hit(e.ProcessID, e.size, e.saddr, true, e.sport, e.dport);
                k.TcpIpSend += e => Hit(e.ProcessID, e.size, e.daddr, false, e.sport, e.dport);
                k.UdpIpRecv += e => Hit(e.ProcessID, e.size, e.saddr, true, e.sport, e.dport);
                k.UdpIpSend += e => Hit(e.ProcessID, e.size, e.daddr, false, e.sport, e.dport);
                k.TcpIpRecvIPV6 += e => Hit(e.ProcessID, e.size, e.saddr, true, e.sport, e.dport);
                k.TcpIpSendIPV6 += e => Hit(e.ProcessID, e.size, e.daddr, false, e.sport, e.dport);
                k.UdpIpRecvIPV6 += e => Hit(e.ProcessID, e.size, e.saddr, true, e.sport, e.dport);
                k.UdpIpSendIPV6 += e => Hit(e.ProcessID, e.size, e.daddr, false, e.sport, e.dport);

                Active = true;
                Status = "Live";
                s.Source.Process();
            }
            catch (Exception ex) { Status = "Trace failed • " + ex.GetType().Name; try { File.WriteAllText(Path.Combine(Dir, "trace-error.txt"), ex.ToString()); } catch { } }
            finally { Active = false; }
        });
    }
    public void Stop(bool save = true)
    {
        try
        {
            session?.Dispose();
        }
        catch { }
        if (save)
            Save();
    }
    public Dictionary<string, Meter> Live = new();
    public Dictionary<string, (int pid, string path)> Paths = new();
    Dictionary<string, Meter> last = new();
    public Queue<(double down, double up)> Chart = new();
    public double Sec = 1;
    long before = Environment.TickCount64;
    Dictionary<string, Queue<(long t, long n)>> windows = new();
    Dictionary<string, long> notices = new();
    public void Check(string key, long n, long now)
    {
        if (!windows.TryGetValue(key, out var q))
            windows[key] = q = new();
        q.Enqueue((now, n));
        while (q.Count > 0 && now - q.Peek().t >= 60000)
            q.Dequeue();
        long minute = q.Sum(x => x.n), burst = q.Where(x => now - x.t < 10000).Sum(x => x.n);
        if (burst < DB.Speed * 1e7 && minute < DB.Volume * 1e6)
            return;
        if (notices.TryGetValue(key, out var prev) && now - prev < 120000)
            return;
        notices[key] = now;
        string msg = key + "   •   " + (burst >= DB.Speed * 1e7 ? $"{burst / 1e6:N1} MB / 10s" : $"{minute / 1e6:N1} MB / 60s");
        DB.Alerts.Insert(0, DateTime.Now.ToString("MM/dd HH:mm:ss") + "     " + msg);
        if (DB.Alerts.Count > 200)
            DB.Alerts.RemoveAt(200);
        Notice?.Invoke(msg);
    }

    [System.Runtime.InteropServices.DllImport("ntdll.dll")]
    static extern int NtQueryInformationProcess(IntPtr process, int info, [System.Runtime.InteropServices.Out] IntPtr[] data, int size, out int written);
    static string Parent(Process p)
    {
        try
        {
            var data = new IntPtr[6];
            if (NtQueryInformationProcess(p.Handle, 0, data, IntPtr.Size * 6, out _) != 0)
                return null;
            using var parent = Process.GetProcessById((int)data[5]);
            if (parent.StartTime > p.StartTime)
                return null;
            return parent.ProcessName;
        }
        catch { return null; }
    }
    static string Describe(string path)
    {
        if (path == null || path.StartsWith(@"\\") || !Path.IsPathFullyQualified(path))
            return null;
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            return string.Join("  •  ", new[] { info.FileDescription, info.CompanyName }.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());
        }
        catch { return null; }
    }
    void Remember(Day day, string name, int pid, string path, string parent, Meter m)
    {
        if (!day.Origins.TryGetValue(name, out var records))
            day.Origins[name] = records = new();
        var rec = records.FirstOrDefault(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase) && x.Parent == parent);
        if (rec == null)
        {
            if (records.Count >= 32)
                return;
            records.Add(rec = new AppOrigin { Path = path, Parent = parent, Description = Describe(path) });
        }
        rec.Pid = pid;
        rec.LastSeen = DateTime.Now;
        rec.Usage.Add(m.Down, m.Up);
    }
    Dictionary<int, (DateTime start, string parent)> parents = new();
    public void Tick()
    {
        long now = Environment.TickCount64;
        Sec = Math.Max(.1, (now - before) / 1000d);
        before = now;
        var day = Today;
        long d = 0, u = 0;
        try
        {
            var cards = NetworkInterface.GetAllNetworkInterfaces().Where(i => i.OperationalStatus == OperationalStatus.Up && (i.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || i.NetworkInterfaceType == NetworkInterfaceType.Ethernet) && i.GetIPProperties().GatewayAddresses.Any() && !Regex.IsMatch(i.Description + " " + i.Name, "virtual|vpn|wintun|tap-windows|hyper-v|loopback", RegexOptions.IgnoreCase)).ToArray();
            Adapter = cards.Length == 0 ? "Offline" : string.Join(" + ", cards.Select(x => x.Name));
            var fresh = new Dictionary<string, Meter>();
            foreach (var c in cards)
            {
                var a = c.GetIPStatistics();
                var cur = fresh[c.Id] = new()
                {
                    Down = a.BytesReceived,
                    Up = a.BytesSent
                };
                if (last.TryGetValue(c.Id, out var b))
                {
                    d += Math.Max(0, cur.Down - b.Down);
                    u += Math.Max(0, cur.Up - b.Up);
                }
            }
            last = fresh;
        }
        catch { Adapter = "Unknown"; last.Clear(); }
        day.Total.Add(d, u);
        Chart.Enqueue((d / Sec, u / Sec));
        while (Chart.Count > 120)
            Chart.Dequeue();
        if (d + u > 0 && !Active)
            Check("Laptop", d + u, now);
        Dictionary<int, Meter> batch;
        lock (gate)
        {
            batch = pending;
            pending = new();
        }
        Live.Clear();
        foreach (var (pid, m) in batch)
        {
            string name = "PID " + pid, path = null, parent = null;
            try
            {
                using var p = Process.GetProcessById(pid);
                name = p.ProcessName;
                try
                {
                    var start = p.StartTime;
                    if (!parents.TryGetValue(pid, out var saved) || saved.start != start)
                    {
                        if (parents.Count > 2048)
                            parents.Clear();
                        parents[pid] = saved = (start, Parent(p));
                    }
                    parent = saved.parent;
                }
                catch { }
                path = p.MainModule?.FileName;
            }
            catch { }
            Remember(day, name, pid, path, parent, m);
            if (path != null)
                Paths[name] = Paths.TryGetValue(name, out var prior) && !String.Equals(prior.path, path, StringComparison.OrdinalIgnoreCase) ? (0, null) : (pid, path);
            if (!Live.TryGetValue(name, out var a))
                Live[name] = a = new();
            a.Add(m.Down, m.Up);
        }
        foreach (var (name, m) in Live)
        {
            if (!day.Apps.TryGetValue(name, out var a))
                day.Apps[name] = a = new();
            a.Add(m.Down, m.Up);
            if (!Relay(name))
                Check(name, m.Sum, now);
        }
    }
}
