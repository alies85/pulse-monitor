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

partial class MonitorWindow : Window
{
    Engine en = new();
    static SolidColorBrush ColorOf(uint rgb) => new(Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
    const uint ink = 0x191e32, muted = 0x626b82, green = 0x007c72, blue = 0x6643da;
    static TextBlock T(string t, int n = 14, uint c = ink, bool latin = false) => new() { Text = t, FontSize = n, Foreground = ColorOf(c), FontWeight = n >= 18 ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, FlowDirection = latin ? FlowDirection.LeftToRight : FlowDirection.LeftToRight };
    static StackPanel S(params UIElement[] a)
    {
        var p = new StackPanel { Spacing = 12 };
        foreach (var x in a)
            p.Children.Add(x);
        return p;
    }
    static Grid R(params UIElement[] a)
    {
        var g = new Grid { ColumnSpacing = 12 };
        int k = 0;
        foreach (var x in a)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn((FrameworkElement)x, k++);
            g.Children.Add(x);
        }
        return g;
    }
    static Border Box(UIElement x, int p = 18) => new() { Background = ColorOf(0xffffff), BorderBrush = ColorOf(0xe0e6ef), BorderThickness = new Thickness(1), Padding = new Thickness(p), CornerRadius = new CornerRadius(14), Child = x };
    static Button Btn(string name, Action action)
    {
        var b = new Button { Content = name, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, CornerRadius = new CornerRadius(8) };
        b.Click += (s, e) => action();
        return b;
    }
    static string Size(double v) => v >= 1e9 ? $"{v / 1e9:N2} GB" : v >= 1e6 ? $"{v / 1e6:N2} MB" : $"{v / 1e3:N1} KB";
    TextBlock down = T("—", 26, green, true), up = T("—", 26, blue, true), total = T("—", 26, ink, true), status = T("", 13, green), error = T("", 13, 0xb14724), peak = T("", 12, muted, true), title = T("", 26);
    StackPanel body = new() { Spacing = 14 }, list = new() { Spacing = 3 }, control = new();
    Canvas graph = new() { Height = 156, FlowDirection = FlowDirection.LeftToRight };

    TextBox search = new() { PlaceholderText = "Find an app" };
    NumberBox rate = new() { Header = "10-second average (MB/s)", Minimum = .01, Maximum = 10000 }, amount = new() { Header = "One-minute total (MB)", Minimum = .1, Maximum = 100000 };
    F.NotifyIcon tray = new() { Text = "Pulse Monitor", Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath) };
    Dictionary<string, (string path, DateTime end)> rules = new();
    string[] labels = { "Overview", "Apps", "History", "Alerts" };
    Button[] links = new Button[4]; int index, step; DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    static TextBlock Note(string s)
    {
        var t = T(s, 13, muted);
        t.TextWrapping = TextWrapping.Wrap;
        t.TextTrimming = TextTrimming.None;
        return t;
    }
    async void Notify(string m, bool test = false)
    {
        try
        {
            await PulseApp.Toast(m, test);
            error.Text = test ? "Test sent to Windows notifications." : m;
        }
        catch (Exception ex) { error.Text = "Notification failed. " + ex.Message; }
    }
    void Test() => Notify("Example app used 32 MB in 10 seconds. This is a test.", true);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd); public MonitorWindow()
    {
        Title = "Pulse | Network Monitor";
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Pulse.ico"));
        var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(AppWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(Math.Min((int)(1110 * scale), area.Width - 30), Math.Min((int)(795 * scale), area.Height - 36)));
        var logo = new Microsoft.UI.Xaml.Controls.Image { Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(Path.Combine(AppContext.BaseDirectory, "Pulse.png"))), Width = 40, Height = 40 };
        var rail = S(new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, Spacing = 10, Children = { logo, T("Pulse", 24, ink, true) } }, T("Network monitor", 13, muted));
        var layout = new Grid { FlowDirection = FlowDirection.LeftToRight, RequestedTheme = ElementTheme.Light, Background = ColorOf(0xf6f7fb) };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rail.Padding = new Thickness(16, 30, 16, 10);
        rail.Spacing = 12;
        var icons = new[] { "\uE80F", "\uECAA", "\uE81C", "\uEA8F" };
        for (int i = 0; i < 4; i++)
        {
            int it = i;
            var b = links[i] = Btn(labels[i], () => Switch(it));
            b.Content = new StackPanel { Spacing = 10, Orientation = Orientation.Horizontal, Children = { new FontIcon { Glyph = icons[i], FontSize = 16 }, T(labels[i]) } };
            b.BorderThickness = new Thickness(0);
            b.Height = 44;
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Margin = new Thickness(0, i == 0 ? 20 : 0, 0, 0);
            rail.Children.Add(b);
        }

        var footer = S(Btn("Hide to tray", () => AppWindow.Hide()));
        footer.Margin = new Thickness(0, 32, 0, 0);
        rail.Children.Add(footer);
        var side = new ScrollViewer { Content = rail, Background = ColorOf(0xffffff) };
        layout.Children.Add(side);
        var page = S(R(title, status), error, body);
        status.HorizontalAlignment = HorizontalAlignment.Right;
        page.Padding = new Thickness(26, 24, 26, 24);
        var sc = new ScrollViewer { Content = page };
        Grid.SetColumn(sc, 1);
        layout.Children.Add(sc);
        Content = layout;
        layout.SizeChanged += (s, e) => { layout.ColumnDefinitions[0].Width = new GridLength(e.NewSize.Width < 800 ? 157 : 202); page.Padding = new Thickness(e.NewSize.Width < 800 ? 10 : 26); };
        rate.Value = en.DB.Speed;
        amount.Value = en.DB.Volume;
        search.TextChanged += (s, e) => { if (index == 1) { cells.Clear(); Refresh(); } };
        Switch(0);
        if (!Engine.Elevated)
            footer.Children.Insert(0, Btn("Enable app tracking", Elevate));
        var q = DispatcherQueue;
        tray.Visible = true;
        void Open(int tab) => q.TryEnqueue(() => { if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter p && p.State == Microsoft.UI.Windowing.OverlappedPresenterState.Minimized) p.Restore(); AppWindow.Show(); Activate(); Switch(tab); });
        bool quitting = false;
        bool check = Environment.GetCommandLineArgs().Contains("--check");
        var nativeMenu = new TrayPopup();
        void Quit()
        {
            quitting = true;
            Close();
        }
        AppWindow.Closing += (s, e) => { if (!quitting && !check && !handover) { e.Cancel = true; AppWindow.Hide(); } };
        void TrayMenu()
        {
            int choice = nativeMenu.ShowMenu(check);
            if (choice == 1)
                Open(0);
            else if (choice == 2)
                Open(1);
            else if (choice == 3)
                Test();
            else if (choice == 4)
                Quit();
        }
        tray.MouseClick += (s, a) => { if (a.Button == F.MouseButtons.Left) Open(0); else if (a.Button == F.MouseButtons.Right) TrayMenu(); };
        en.Notice = m => { error.Text = m; Notify(m); };
        Recover();
        en.Start();
        en.Tick();
        timer.Tick += (s, e) =>
        {
            en.Tick();
            if (++step % 15 == 0)
                en.Save();
            foreach (var r in rules.Where(k => k.Value.end <= DateTime.Now).ToList())
                Release(r.Key);
            if (AppWindow.IsVisible)
                Refresh();
            if (step == 3 && Environment.GetCommandLineArgs().Contains("--notify"))
                Test();
            if (Environment.GetCommandLineArgs().Contains("--check"))
            {
                if (step == 1 || step == 7)
                    Open(0);
                if (step == 6)
                    AppWindow.Hide();
                if (step >= 2 && step <= 5 || step >= 8 && step <= 11)
                {
                    if (!AppWindow.IsVisible)
                        throw new Exception("Tray activation failed");
                    var button = links[(step - 1) % 4];
                    button.ApplyTemplate();
                    if (Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(button) == 0)
                        throw new Exception("Missing button template");
                    var peer = new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(button);
                    ((Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)peer).Invoke();
                }
                if (step == 12)
                    TrayMenu();
                if (step == 14 && !nativeMenu.Dismissed)
                    throw new Exception("Menu dismissal check failed");
                if (step == 15)
                {
                    File.WriteAllText(Path.Combine(Engine.Dir, "checked.txt"), DateTime.Now.ToString());
                    Close();
                }
            }
        };
        timer.Start();
        Closed += (s, a) => { quitting = true; nativeMenu.DestroyHandle(); foreach (var key in rules.Keys.ToList()) Release(key); timer.Stop(); tray.Dispose(); en.Stop(!handover); };
    }

    bool handover;
    async void Elevate()
    {
        if (handover)
            return;
        handover = true;
        timer.Stop();
        en.Save();
        ((Grid)Content).IsHitTestVisible = false;
        var tag = Guid.NewGuid().ToString("N");
        try
        {
            using var signal = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\PulseReady-" + tag);
            using var host = new NamedPipeServerStream("PulseNotify-" + tag, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            using var stop = new CancellationTokenSource();
            PulseApp.ReleaseSlot();
            using var child = Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--admin " + tag) { UseShellExecute = true, Verb = "runas" });
            bool ready = await System.Threading.Tasks.Task.Run(() => { for (int i = 0; i < 200; i++) { if (signal.WaitOne(150)) return true; if (child.HasExited) break; } return false; });
            if (ready)
            {
                tray.Visible = false;
                AppWindow.Hide();
                var server = PulseApp.Listen(host, stop.Token);
                try
                {
                    await child.WaitForExitAsync();
                }
                finally { stop.Cancel(); try { await server; } catch { } }
                Close();
                return;
            }
            error.Text = "App tracking did not start. Try again.";
        }
        catch { error.Text = "Admin access was canceled or unavailable."; }
    ((Grid)Content).IsHitTestVisible = true;
        if (PulseApp.Acquire())
        {
            handover = false;
            timer.Start();
        }
        else
        {
            error.Text = "Another Pulse instance is starting. Check the taskbar.";
            error.Visibility = Visibility.Visible;
        }
    }
    Button Identity(Day day, string name)
    {
        var b = Btn(name, () => Details(day, name));
        b.Background = ColorOf(0xf6f4ff);
        b.BorderThickness = new Thickness(0);
        b.HorizontalContentAlignment = HorizontalAlignment.Left;
        b.Content = T(name, 13, blue);
        ToolTipService.SetToolTip(b, "View process details for " + name);
        return b;
    }
    async void Details(Day day, string name)
    {
        if (editing)
            return;
        editing = true;
        try
        {
            var pane = S();
            var total = day.Apps[name];
            pane.Children.Add(R(T("↓ " + Size(total.Down), 14, green), T("↑ " + Size(total.Up), 14, blue)));
            long known = 0;
            if (day.Origins.TryGetValue(name, out var records))
            {
                foreach (var rec in records.OrderByDescending(x => x.LastSeen))
                {
                    known += rec.Usage.Sum;
                    var path = Note(rec.Path ?? "Executable path unavailable");
                    path.IsTextSelectionEnabled = true;
                    path.TextWrapping = TextWrapping.Wrap;
                    var items = S(T("Last PID " + rec.Pid + "   •   " + rec.LastSeen.ToString("MMM d, HH:mm:ss"), 13), path);
                    if (!string.IsNullOrEmpty(rec.Description))
                        items.Children.Add(Note(rec.Description));
                    items.Children.Add(Note("Parent process: " + (rec.Parent ?? "Unknown")));
                    items.Children.Add(R(T("↓ " + Size(rec.Usage.Down), 13, green), T("↑ " + Size(rec.Usage.Up), 13, blue)));
                    pane.Children.Add(Box(items, 12));
                }
            }
            if (total.Sum > known || known == 0)
                pane.Children.Add(Note(Size(Math.Max(0, total.Sum - known)) + " has no recorded process details. Earlier versions only saved totals by name."));
            if (name.Equals("go", StringComparison.OrdinalIgnoreCase))
                pane.Children.Add(Note("Go is a developer tool. It can download modules during a build. The parent process may be a terminal or editor."));
            pane.Children.Add(Note("Process IDs can be reused. The last PID is shown for each executable and parent. Command lines are not recorded."));
            var dialog = new ContentDialog { XamlRoot = Content.XamlRoot, Title = name, Content = new ScrollViewer { MaxHeight = 390, Content = pane }, CloseButtonText = "Close" };
            await dialog.ShowAsync();
        }
        finally { editing = false; }
    }
    Border alertCard; Grid paramsRow; StackPanel overview;
    Dictionary<string, (Border row, TextBlock d, TextBlock u, TextBlock total)> cells = new(); string stamp = ""; bool editing;
    void Switch(int n)
    {
        if (index == n && body.Children.Count > 0)
            return;
        for (int i = 0; i < 4; i++)
        {
            links[i].Background = ColorOf(i == n ? 0xeee9ffu : 0xffffffu);
        }
        stamp = "";
        cells.Clear();
        list.Children.Clear();
        index = n;
        title.Text = labels[n];
        body.Children.Clear();
        error.Text = "";
        if (n == 0)
        {
            if (overview == null)
            {
                overview = S(R(Box(S(T("↓   Download", 14, green), down)), Box(S(T("↑   Upload", 14, blue), up)), Box(S(T("Today"), total))), Box(S(R(T("Network activity", 18), peak), graph, R(T("2 min ago", 12, muted), T("●  Download", 13, green), T("●  Upload", 13, blue), T("Now", 12, muted)))));
            }
            body.Children.Add(overview);
            body.Children.Add(R(T("Top apps today", 18), Btn("View all apps  →", () => Switch(1))));
        }
        if (n == 1)
        {
            body.Children.Add(search);
            body.Children.Add(control);
            body.Children.Add(Note(Engine.Elevated ? "Select an app name for details. Manage pauses outbound traffic or limits uploads." : "Enable app tracking in the sidebar to identify apps and manage their traffic."));
        }
        if (n == 2)
            body.Children.Add(Note("Expand a day and select an app name for process details. Up to 90 recorded days are kept."));
        if (n == 3)
        {
            body.Children.Add(alertCard ??= Box(S(T("High usage alerts", 18), Note("Notify when either threshold is reached. Each app has a two-minute cooldown. Without app tracking, thresholds apply to the entire laptop."), paramsRow ??= R(rate, amount), R(Btn("Send test notification", Test), Btn("Save thresholds", () => { if (double.IsFinite(rate.Value) && double.IsFinite(amount.Value)) { en.DB.Speed = rate.Value; en.DB.Volume = amount.Value; en.Save(); error.Text = "Alert thresholds saved."; } else error.Text = "Enter both thresholds."; })))));
            body.Children.Add(T("Recent alerts", 18));
        }
        body.Children.Add(list);
        Refresh();
    }
    void Refresh()
    {
        status.Text = "●  " + en.Status + "    /    " + en.Adapter;
        error.Visibility = error.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        if (index == 0)
        {
            var z = en.Chart.LastOrDefault();
            down.Text = Size(z.down) + "/s";
            up.Text = Size(z.up) + "/s";
            total.Text = Size(en.Today.Total.Sum);
            Draw();
        }
        if (editing)
            return;
        if (index == 2 && list.Children.Count > 0)
            return;
        if (index == 3 && stamp == "a" + en.DB.Alerts.FirstOrDefault())
            return;
        if (index == 3)
            stamp = "a" + en.DB.Alerts.FirstOrDefault();
        if (index == 1 && cells.Count > 0 && stamp == "r" + string.Join(",", rules.Keys) && step % 5 != 0)
        {
            foreach (var (name, c) in cells)
            {
                var v = en.Live.GetValueOrDefault(name) ?? new();
                c.d.Text = Size(v.Down / en.Sec) + "/s";
                c.u.Text = Size(v.Up / en.Sec) + "/s";
                c.total.Text = Size(en.Today.Apps.GetValueOrDefault(name)?.Sum ?? 0);
            }
            return;
        }
        cells.Clear();
        list.Children.Clear();
        if (index < 2)
        {
            var day = en.Today;
            var entries = day.Apps.Where(x => index != 1 || x.Key.Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => index == 0 ? x.Value.Sum : en.Live.GetValueOrDefault(x.Key)?.Sum ?? 0).ThenByDescending(x => x.Value.Sum);
            void Rows(bool relay)
            {
                var rows = entries.Where(x => Engine.Relay(x.Key) == relay).Take(index == 0 ? 5 : 200).ToList();
                if (rows.Count == 0)
                    return;
                if (relay)
                {
                    list.Children.Add(T("VPN relays", 18));
                    list.Children.Add(Note("Already reflected in adapter traffic. Do not add these bytes to app totals."));
                }
                list.Children.Add(R(T("Application", 13, muted), T("Download", 13, green), T("Upload", 13, blue), T("Today", 13, muted), T("")));
                foreach (var pair in rows)
                {
                    var name = pair.Key;
                    var v = en.Live.GetValueOrDefault(name) ?? new();
                    UIElement action = T("");
                    if (index == 1)
                    {
                        bool found = en.Paths.TryGetValue(name, out var p);
                        if (!relay && found && Safe(p.path))
                            action = Btn("Manage", () => Manage(p.path));
                        else
                        {
                            string reason = relay ? "VPN relay" : !Engine.Elevated ? "Needs admin" : !found ? "No path" : p.path == null ? "Multiple paths" : !File.Exists(p.path) ? "Unavailable" : "Protected";
                            var note = T(reason, 12, muted);
                            ToolTipService.SetToolTip(note, reason switch
                            {
                                "VPN relay" => "Managing this relay could disconnect other apps.",
                                "Needs admin" => "Enable app tracking and accept the Windows prompt.",
                                "No path" => "No accessible executable path yet. Wait for new traffic in this session.",
                                "Multiple paths" => "More than one executable used this name. No rule was applied.",
                                "Unavailable" => "The recorded executable is no longer available.",
                                _ => "Windows, Pulse, VPN and unsupported paths are excluded."
                            });
                            action = note;
                        }
                    }
                    var label = Identity(day, name);
                    var dl = T(Size(v.Down / en.Sec) + "/s", 13, green);
                    var ul = T(Size(v.Up / en.Sec) + "/s", 13, blue);
                    var sum = T(Size(pair.Value.Sum), 13);
                    var row = Box(R(label, dl, ul, sum, action), 9);
                    cells[name] = (row, dl, ul, sum);
                    list.Children.Add(row);
                }
            }
            Rows(false);
            if (index == 1)
                Rows(true);
            if (list.Children.Count == 0)
                list.Children.Add(Note(Engine.Elevated ? "No matching traffic yet." : "Enable app tracking to see individual apps."));
            if (index == 1)
            {
                string sig = "r" + string.Join(",", rules.Keys);
                if (sig != stamp)
                {
                    stamp = sig;
                    control.Children.Clear();
                    foreach (var (id, r) in rules)
                        control.Children.Add(Box(R(T(Path.GetFileName(r.path)), T(id.StartsWith("PulseCap-") ? "Upload limited" : "Paused", 14, blue), T(r.end == DateTime.MaxValue ? "Until resumed" : r.end.ToString("HH:mm:ss")), Btn("Resume", () => Release(id))), 10));
                }
            }
        }
        else if (index == 2)
        {
            foreach (var (d, v) in en.DB.Days.OrderByDescending(x => x.Key))
            {
                var details = S(R(T("Application", 13, muted), T("↓  Download", 13, green), T("↑  Upload", 13, blue), T("Total", 13, muted)));
                foreach (var (name, m) in v.Apps.Where(x => !Engine.Relay(x.Key)).OrderByDescending(x => x.Value.Sum))
                    details.Children.Add(R(Identity(v, name), T("↓  " + Size(m.Down), 14, green), T("↑  " + Size(m.Up), 14, blue), T(Size(m.Sum))));
                list.Children.Add(new Expander { Header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Children = { T(d), T("↓  " + Size(v.Total.Down), 14, green), T("↑  " + Size(v.Total.Up), 14, blue), T(Size(v.Total.Sum)) } }, Content = details, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch });
            }
        }
        else
        {
            if (en.DB.Alerts.Count == 0)
                list.Children.Add(Note("No alerts yet."));
            foreach (var a in en.DB.Alerts)
                list.Children.Add(Box(T(a), 10));
        }
    }
    void Draw()
    {
        graph.Children.Clear();
        double w = graph.ActualWidth;
        if (w < 2)
            return;
        var data = en.Chart.ToArray();
        double max = Math.Max(1000, data.Select(p => Math.Max(p.down, p.up)).DefaultIfEmpty().Max());
        peak.Text = "Peak   " + Size(max) + "/s";
        for (int i = 0; i < 5; i++)
            graph.Children.Add(new Line { X2 = w, Y1 = 4 + 36 * i, Y2 = 4 + 36 * i, Stroke = ColorOf(0xe6edf4), StrokeThickness = 1 });
        foreach (bool d in new[] { true, false })
        {
            var l = new Polyline { Stroke = ColorOf(d ? green : blue), StrokeThickness = 2.6 };
            for (int i = 0; i < data.Length; i++)
                l.Points.Add(new Point((120 - data.Length + i) * w / 119, 148 - 142 * (d ? data[i].down : data[i].up) / max));
            graph.Children.Add(l);
        }
    }
}
