using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DesktopNook.App;

internal partial class TrayMenu : ContextMenu
{
    internal static readonly string[] Labels = ["打开番茄桌面", "打开设置", "退出并结束进程"];

    private TrayMenu(MainWindow window, bool background)
    {
        InitializeComponent();
        PlacementTarget = window;
        // 托盘弹窗没有主窗口的模糊背板，保留主题色相并隔开桌面壁纸。
        var color = ((SolidColorBrush)window.FindResource("GlassMenu")).Color;
        color.A = 255;
        Background = new SolidColorBrush(color);
        Logo.Source = ShellIntegration.AppIcon;
        VersionLabel.Text = MainWindow.CurrentVersionLabel;
        StatusLabel.Text = background ? "后台运行中" : "面板已显示";
        OpenItem.Header = Labels[0];
        OpenItem.InputGestureText = HotKeyService.Display;
        OpenItem.Click += (_, _) => window.ShowPanel();
        SettingsItem.Header = Labels[1];
        SettingsItem.Click += (_, _) => window.OpenSettingsFromTray();
        ExitItem.Header = Labels[2];
        ExitItem.Click += (_, _) => window.Quit();
    }

    internal static MenuItem? FindExitItem(ContextMenu menu) => (menu as TrayMenu)?.ExitItem;

    internal static ContextMenu Open(MainWindow window, bool background)
    {
        var menu = new TrayMenu(window, background);
        var cursor = CursorPoint();
        var scale = DpiScale(cursor);
        menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        menu.HorizontalOffset = cursor.X / scale - 24;
        menu.VerticalOffset = cursor.Y / scale - menu.DesiredSize.Height;
        menu.IsOpen = true;
        return menu;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT point);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT point, uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

    private static POINT CursorPoint()
    {
        if (GetCursorPos(out var point)) return point;
        var work = SystemParameters.WorkArea;
        return new POINT { X = (int)work.Right, Y = (int)work.Bottom };
    }

    // 以光标所在显示器的有效 DPI 为准（多显示器混合缩放时菜单不会跑到别处）；
    // 老系统缺少 shcore.dll 时退回主窗口的 DPI 变换，再不行按 96 DPI 处理。
    private static double DpiScale(POINT cursor)
    {
        try
        {
            var monitor = MonitorFromPoint(cursor, 2); // MONITOR_DEFAULTTONEAREST
            if (monitor != IntPtr.Zero && GetDpiForMonitor(monitor, 0, out uint dpiX, out _) == 0 && dpiX >= 96)
                return dpiX / 96d;
        }
        catch { /* 非 Win10 环境忽略 */ }
        try
        {
            var source = PresentationSource.FromVisual(Application.Current.MainWindow);
            if (source?.CompositionTarget is not null) return Math.Max(1d, source.CompositionTarget.TransformToDevice.M11);
        }
        catch { /* 窗口尚未加载 */ }
        return 1d;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out RECT rect);

    // 点 × 后主窗口是隐藏的，Popup 的 StaysOpen=false 拿不到「点到别处」的失焦通知，
    // 因此由托盘的全局鼠标钩子自己按 Popup HWND 的屏幕矩形判断点击是否落在菜单内。
    // 返回屏幕物理像素矩形（与 GetCursorPos / 钩子回调里的坐标同一坐标系）。
    internal static bool TryGetMenuRect(ContextMenu menu, out Rect bounds)
    {
        bounds = default;
        try
        {
            if (PresentationSource.FromVisual(menu) is not System.Windows.Interop.HwndSource source || source.Handle == IntPtr.Zero)
                return false;
            if (!GetWindowRect(source.Handle, out var native)) return false;
            bounds = new Rect(native.Left, native.Top, native.Right - native.Left, native.Bottom - native.Top);
            return bounds.Width > 0 && bounds.Height > 0;
        }
        catch { return false; }
    }

    // 拿不到 Popup 矩形时保守地当作「在菜单内」，避免菜单刚弹出就被误关。
    internal static bool ContainsScreenPoint(ContextMenu menu, int x, int y) =>
        !TryGetMenuRect(menu, out var bounds) || bounds.Contains(x, y);
}
