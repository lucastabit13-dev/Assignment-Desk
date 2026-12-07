using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("Assignment Desk")]
[assembly: AssemblyDescription("A Windows workspace for assignment setup and Codex handoff.")]
[assembly: AssemblyProduct("Assignment Desk")]
[assembly: AssemblyVersion("1.4.1.0")]
[assembly: AssemblyFileVersion("1.4.1.0")]

internal static class Program
{
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [STAThread]
    private static void Main()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}

internal abstract class PaperWindow : Form
{
    private const int CaptionStyle = 0x00C00000;
    private const int CalculateNonClient = 0x0083;
    private const int HitTestNonClient = 0x0084;
    private const int PressNonClient = 0x00A1;
    private const int GetMinMaxInfo = 0x0024;
    private const int SystemCommand = 0x0112;
    private const int MinimizeWindow = 0xF020;
    private const int MaximizeWindow = 0xF030;
    private const int RestoreWindow = 0xF120;
    private const int HitClient = 1;
    private const int HitCaption = 2;
    private const int HitLeft = 10;
    private const int HitRight = 11;
    private const int HitTop = 12;
    private const int HitTopLeft = 13;
    private const int HitTopRight = 14;
    private const int HitBottom = 15;
    private const int HitBottomLeft = 16;
    private const int HitBottomRight = 17;
    private Size normalSize;

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowLimits
    {
        public Point Reserved;
        public Point MaxSize;
        public Point MaxPosition;
        public Point MinTrackSize;
        public Point MaxTrackSize;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);

    protected int ResizeEdge { get; set; }

    protected void EnableWindowDrag(params Control[] surfaces)
    {
        foreach (Control surface in surfaces)
            surface.MouseDown += DragWindow;
    }

    private void DragWindow(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;
        if (e.Clicks == 2)
        {
            ToggleMaximized();
            return;
        }
        Point point = ((Control)sender).PointToScreen(e.Location);
        var position = new IntPtr((point.X & 0xffff) | (point.Y << 16));
        ReleaseCapture();
        SendMessage(Handle, PressNonClient, new IntPtr(HitCaption), position);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.Style &= ~CaptionStyle;
            return parameters;
        }
    }

    protected void ToggleMaximized()
    {
        if (WindowState == FormWindowState.Maximized)
        {
            ShowWindow(Handle, 9); // SW_RESTORE
            RestoreNormalSize();
        }
        else
        {
            normalSize = Size;
            ShowWindow(Handle, 3); // SW_MAXIMIZE
        }
    }

    protected void Minimize()
    {
        if (WindowState == FormWindowState.Normal)
            normalSize = Size;
        ShowWindow(Handle, 6); // SW_MINIMIZE, activates the next window
    }

    private void RestoreNormalSize()
    {
        if (WindowState == FormWindowState.Normal && !normalSize.IsEmpty)
            Size = normalSize;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2;
        DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
        Color line = PaperTheme.Line;
        int border = line.R | (line.G << 8) | (line.B << 16);
        DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));
    }

    protected override void WndProc(ref Message message)
    {
        switch (message.Msg)
        {
            case CalculateNonClient:
                // Keep native window behavior while extending the app to the edges.
                message.Result = IntPtr.Zero;
                return;
            case HitTestNonClient:
                long packedPoint = message.LParam.ToInt64();
                var point = PointToClient(new Point(unchecked((short)packedPoint),
                    unchecked((short)(packedPoint >> 16))));
                if (ClientRectangle.Contains(point))
                {
                    message.Result = (IntPtr)HitTest(point);
                    return;
                }
                break;
            case GetMinMaxInfo:
                base.WndProc(ref message);
                FitMaximizedWindow(message.LParam);
                return;
            case SystemCommand:
                int command = (int)(message.WParam.ToInt64() & 0xFFF0);
                FormWindowState previousState = WindowState;
                if ((command == MaximizeWindow || command == MinimizeWindow) && previousState == FormWindowState.Normal)
                    normalSize = Size;
                base.WndProc(ref message);
                // The default restore can add the invisible sizing frame to the previous window size.
                if (command == RestoreWindow && previousState != FormWindowState.Normal)
                    RestoreNormalSize();
                return;
        }
        base.WndProc(ref message);
    }

    private int HitTest(Point point)
    {
        if (WindowState == FormWindowState.Normal)
        {
            bool left = point.X < ResizeEdge;
            bool right = point.X >= ClientSize.Width - ResizeEdge;
            if (point.Y < ResizeEdge)
                return left ? HitTopLeft : right ? HitTopRight : HitTop;
            if (point.Y >= ClientSize.Height - ResizeEdge)
                return left ? HitBottomLeft : right ? HitBottomRight : HitBottom;
            if (left)
                return HitLeft;
            if (right)
                return HitRight;
        }
        return HitClient;
    }

    private void FitMaximizedWindow(IntPtr nativeLimits)
    {
        if (nativeLimits == IntPtr.Zero || !IsHandleCreated)
            return;
        Screen monitor = Screen.FromHandle(Handle);
        var limits = (WindowLimits)Marshal.PtrToStructure(nativeLimits, typeof(WindowLimits));
        Rectangle area = monitor.WorkingArea;
        limits.MaxPosition = new Point(area.Left - monitor.Bounds.Left, area.Top - monitor.Bounds.Top);
        limits.MaxSize = new Point(area.Width, area.Height);
        Marshal.StructureToPtr(limits, nativeLimits, false);
    }
}
