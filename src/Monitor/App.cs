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

public partial class PulseApp : Application
{
    public PulseApp()
    {
        UnhandledException += (s, e) => File.WriteAllText(Path.Combine(Engine.Dir, "ui.log"), e.Exception.ToString());
        InitializeComponent();
    }
    Window window;
    public const string AppId = "PulseMonitor.Desktop";
    static string channel;
    static readonly SemaphoreSlim sending = new(1, 1);
    public static async Task Toast(string message, bool test)
    {
        if (!Engine.Elevated)
        {
            Native(message, test);
            return;
        }
        if (channel == null)
            throw new InvalidOperationException("Start Pulse normally, then enable app tracking.");
        await sending.WaitAsync();
        try
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            using var pipe = new NamedPipeClientStream(".", channel, PipeDirection.InOut, PipeOptions.Asynchronous, System.Security.Principal.TokenImpersonationLevel.Identification);
            await pipe.ConnectAsync(3500, deadline.Token);
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(message);
            if (bytes.Length > 2048)
                throw new InvalidOperationException("Alert too long.");
            byte[] header = { (byte)(test ? 1 : 0), (byte)(bytes.Length >> 8), (byte)bytes.Length };
            await pipe.WriteAsync(header, deadline.Token);
            await pipe.WriteAsync(bytes, deadline.Token);
            byte[] answer = new byte[1];
            await pipe.ReadExactlyAsync(answer, deadline.Token);
            await pipe.WriteAsync(answer, deadline.Token);
            if (answer[0] != 1)
                throw new InvalidOperationException("Windows declined the notification. Check notification settings.");
        }
        finally { sending.Release(); }
    }
    public static async Task Listen(NamedPipeServerStream pipe, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await pipe.WaitForConnectionAsync(stop);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
                timeout.CancelAfter(5000);
                byte[] header = new byte[3];
                await pipe.ReadExactlyAsync(header, timeout.Token);
                int length = header[1] * 256 + header[2];
                if (length < 1 || length > 2048 || header[0] > 1)
                    continue;
                byte[] payload = new byte[length];
                await pipe.ReadExactlyAsync(payload, timeout.Token);
                byte result = 0;
                try
                {
                    Native(System.Text.Encoding.UTF8.GetString(payload), header[0] == 1);
                    result = 1;
                }
                catch { }
                await pipe.WriteAsync(new byte[] { result }, timeout.Token);
                await pipe.ReadExactlyAsync(new byte[1], timeout.Token);
            }
            catch (OperationCanceledException) { }
            catch (IOException) { }
            catch (ObjectDisposedException) { return; }
            finally { try { if (pipe.IsConnected) pipe.Disconnect(); } catch { } }
        }
    }
    static void Native(string message, bool test)
    {
#if STORE_PACKAGE
        var n = ToastNotificationManager.CreateToastNotifier();
#else
        var n = ToastNotificationManager.CreateToastNotifier(AppId);
#endif
        if (n.Setting != NotificationSetting.Enabled)
            throw new InvalidOperationException("Notifications disabled in Windows Settings.");
        var doc = new Windows.Data.Xml.Dom.XmlDocument();
        doc.LoadXml("<toast><visual><binding template=\"ToastGeneric\"><text>" + (test ? "Test alert" : "High network usage") + "</text><text>" + System.Security.SecurityElement.Escape(message) + "</text></binding></visual></toast>");
        var toast = new ToastNotification(doc) { Tag = test ? "Preview" : Guid.NewGuid().ToString("N").Substring(0, 14), ExpirationTime = DateTimeOffset.Now.AddHours(2) };
        n.Show(toast);
    }
    static FileStream slot;
    public static bool Acquire()
    {
        if (slot != null)
            return true;
        try
        {
            slot = new FileStream(Path.Combine(Engine.Dir, "instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch (IOException) { return false; }
    }
    public static void ReleaseSlot()
    {
        slot?.Dispose();
        slot = null;
    }
    static string ready;
    static bool atLogon;
    static void RunNotifier(string tag)
    {
        using var host = new NamedPipeServerStream("PulseNotify-" + tag, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var stop = new CancellationTokenSource();
        var server = Listen(host, stop.Token);
        using var self = Process.GetCurrentProcess();
        int remaining = 120;
        while (remaining-- > 0 && !server.IsCompleted)
        {
            foreach (var other in Process.GetProcessesByName("PulseMonitor"))
            {
                using (other)
                    try
                    {
                        if (other.Id != self.Id && other.SessionId == self.SessionId)
                            remaining = 3;
                    }
                    catch { }
            }
            Thread.Sleep(1000);
        }
        stop.Cancel();
        server.GetAwaiter().GetResult();
    }
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 2 && Guid.TryParseExact(args[1], "N", out _))
        {
            if (args[0] == "--notifier")
            {
                if (!Engine.Elevated)
                    RunNotifier(args[1]);
                return;
            }
            if (args[0] == "--logon")
            {
                if (!Engine.Elevated)
                    return;
                atLogon = true;
                channel = "PulseNotify-" + args[1];
            }
        }

        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        if (args.Contains("--check"))
            Engine.Dir = Path.Combine(Engine.Dir, "SelfTest");
        var dir = Engine.Dir;
        Directory.CreateDirectory(dir);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => File.WriteAllText(Path.Combine(dir, "winui-error.log"), e.ExceptionObject.ToString());
        if (!Acquire())
        {
            if (atLogon)
                return;
            F.MessageBox.Show("Pulse is already running. Open it from the notification area.");
            return;
        }
        if (args.Length == 2 && args[0] == "--admin" && Engine.Elevated && Guid.TryParseExact(args[1], "N", out _))
        {
            ready = @"Local\PulseReady-" + args[1];
            channel = "PulseNotify-" + args[1];
        }
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Start(p => { SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread())); new PulseApp(); });
        ReleaseSlot();
    }
    protected override void OnLaunched(LaunchActivatedEventArgs e)
    {
        try
        {
            window = new MonitorWindow();
            window.Activate();
            if (atLogon || Environment.GetCommandLineArgs().Contains("--check"))
                window.AppWindow.Hide();
            if (ready != null)
            {
                try
                {
                    using var signal = EventWaitHandle.OpenExisting(ready);
                    signal.Set();
                }
                catch { }
            }
        }
        catch (Exception err) { File.WriteAllText(Path.Combine(Engine.Dir, "start.log"), err.ToString()); Exit(); }
    }
}
