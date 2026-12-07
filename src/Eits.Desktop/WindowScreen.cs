using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using Eits.Core;

namespace Eits.Desktop;

/// <summary>
/// Reads monitor work areas in the same per-monitor device-independent space WPF uses for
/// <see cref="Window.Left"/> and applies <see cref="WindowPlacement"/>.
/// </summary>
static class WindowScreen
{
    public static void Fit(Window window)
    {
        var areas = WorkAreas();
        if (areas.Count == 0) return;
        Apply(window, WindowPlacement.Fit(new(window.Left, window.Top, window.Width, window.Height), window.MinWidth, window.MinHeight, areas));
    }

    /// <summary>Puts a modeless window on the right of the owner's monitor, fully inside that work area.</summary>
    public static void FitBeside(Window window, Window owner)
    {
        var areas = WorkAreas();
        if (areas.Count == 0) return;
        var host = WindowPlacement.HostArea(new(owner.Left, owner.Top, owner.Width, owner.Height), areas);
        double marginX = host.Width > WindowPlacement.EdgeMargin * 2 + 1 ? WindowPlacement.EdgeMargin : 0;
        double marginY = host.Height > WindowPlacement.EdgeMargin * 2 + 1 ? WindowPlacement.EdgeMargin : 0;
        double availW = Math.Max(1, host.Width - 2 * marginX);
        double availH = Math.Max(1, host.Height - 2 * marginY);
        double width = double.IsFinite(window.Width) && window.Width > 0 ? window.Width : window.MinWidth;
        double height = double.IsFinite(window.Height) && window.Height > 0 ? window.Height : window.MinHeight;
        double floor = Math.Min(Math.Max(window.MinWidth, 0), availW);
        width = Math.Min(width, Math.Max(availW / 3, floor));
        height = Math.Min(height, availH);
        var requested = new PlacementRect(host.Right - marginX - width, host.Top + marginY, width, height);
        Apply(window, WindowPlacement.Fit(requested, window.MinWidth, window.MinHeight, areas));
    }

    public static void Apply(Window window, PlacementRect fitted)
    {
        if (!fitted.HasOrigin || !fitted.HasSize) return;
        // WPF enforces MinWidth in WM_GETMINMAXINFO. A design minimum larger than the work area
        // would grow the HWND back past the screen after this placement.
        if (fitted.Width < window.MinWidth) window.MinWidth = fitted.Width;
        if (fitted.Height < window.MinHeight) window.MinHeight = fitted.Height;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Width = fitted.Width;
        window.Height = fitted.Height;
        window.Left = fitted.Left;
        window.Top = fitted.Top;
    }

    public static IReadOnlyList<PlacementRect> WorkAreas()
    {
        try
        {
            var found = ReadMonitors();
            if (found.Count > 0) return found;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or Win32Exception)
        {
        }
        var primary = SystemParameters.WorkArea;
        return primary.Width > 0 && primary.Height > 0
            ? [new PlacementRect(primary.Left, primary.Top, primary.Width, primary.Height)]
            : [];
    }

    readonly record struct MonitorRead(IntPtr Handle, NativeRect Work, uint DpiX, uint DpiY);

    static List<PlacementRect> ReadMonitors()
    {
        var raw = new List<MonitorRead>();
        MonitorEnumProc callback = (IntPtr hMonitor, IntPtr _, IntPtr _, IntPtr _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(hMonitor, ref info)) return true;
            var work = info.Work;
            if (work.Right <= work.Left || work.Bottom <= work.Top) return true;
            uint dpiX = 0, dpiY = 0;
            if (GetDpiForMonitor(hMonitor, 0, out uint x, out uint y) == 0 && x > 0 && y > 0) { dpiX = x; dpiY = y; }
            raw.Add(new MonitorRead(hMonitor, work, dpiX, dpiY));
            return true;
        };
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
        // Same conversion WPF uses to decide which monitor contains a logical point: physical pixels / (dpi/96).
        // If a monitor's DPI cannot be read, SystemParameters is already in that logical space for the primary.
        if (raw.Count == 0 || raw.Any(m => m.DpiX == 0 || m.DpiY == 0)) return [];
        if (raw.Count > 1 && GetCursorPos(out var cursor))
        {
            var nearest = MonitorFromPoint(cursor, 2);
            int index = raw.FindIndex(m => m.Handle == nearest);
            if (index > 0)
            {
                var preferred = raw[index];
                raw.RemoveAt(index);
                raw.Insert(0, preferred);
            }
        }
        return raw.Select(m => new PlacementRect(
            m.Work.Left / (m.DpiX / 96.0), m.Work.Top / (m.DpiY / 96.0),
            (m.Work.Right - m.Work.Left) / (m.DpiX / 96.0), (m.Work.Bottom - m.Work.Top) / (m.DpiY / 96.0))).ToList();
    }

    [return: MarshalAs(UnmanagedType.Bool)]
    delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr rect, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct NativePoint
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public int Flags;
    }

    [DllImport("user32.dll")]
    static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)]
    static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    static extern bool GetCursorPos(out NativePoint point);

    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("shcore.dll")]
    static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);
}
