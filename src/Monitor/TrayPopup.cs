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

sealed class TrayPopup : F.NativeWindow
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
    [System.Runtime.InteropServices.DllImport("user32.dll", ExactSpelling = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern bool AppendMenuW(IntPtr m, uint f, nuint id, string label);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr m);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EndMenu();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
    [System.Runtime.InteropServices.DllImport("user32.dll", ExactSpelling = true)] static extern bool PostMessageW(IntPtr w, uint msg, IntPtr wp, IntPtr lp);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int TrackPopupMenuEx(IntPtr m, uint f, int x, int y, IntPtr w, IntPtr param);
    bool active, testing;
    public bool Dismissed;
    public TrayPopup()
    {
        CreateHandle(new F.CreateParams { Caption = "Pulse tray owner", Style = unchecked((int)0x80000000), ExStyle = 0x80 });
    }
    protected override void WndProc(ref F.Message msg)
    {
        if (active && testing && msg.Msg == 0x211)
            PostMessageW(Handle, 0x1C, IntPtr.Zero, IntPtr.Zero);
        if (active && (msg.Msg == 0x1C && msg.WParam == IntPtr.Zero || msg.Msg == 0x1F || msg.Msg == 0x06 && (msg.WParam.ToInt64() & 65535) == 0))
        {
            Dismissed = true;
            EndMenu();
        }
        base.WndProc(ref msg);
    }
    public int ShowMenu(bool check)
    {
        if (active)
            return 0;
        var h = CreatePopupMenu();
        if (h == IntPtr.Zero)
            return 0;
        try
        {
            AppendMenuW(h, 0, 1, "Overview");
            AppendMenuW(h, 0, 2, "Apps");
            AppendMenuW(h, 0, 3, "Test notification");
            AppendMenuW(h, 0x800, 0, null);
            AppendMenuW(h, 0, 4, "Exit Pulse");
            var p = F.Cursor.Position;
            testing = check;
            SetForegroundWindow(Handle);
            active = true;
            return TrackPopupMenuEx(h, 0x102, p.X, p.Y, Handle, IntPtr.Zero);
        }
        finally { active = false; DestroyMenu(h); PostMessageW(Handle, 0, IntPtr.Zero, IntPtr.Zero); }
    }
}
