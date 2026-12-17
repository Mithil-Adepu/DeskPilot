using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace DeskPilot;

public record WindowRef(nint Handle, string Title, uint Process)
{
    public override string ToString() => Title;
}
internal static class Win
{
    internal delegate bool EnumProc(nint hwnd, nint param);
    [DllImport("user32")] static extern bool EnumWindows(EnumProc callback, nint param);
    [DllImport("user32")] internal static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint hwnd, StringBuilder text, int len);
    [DllImport("user32")] internal static extern uint GetWindowThreadProcessId(nint hwnd, out uint process);
    [DllImport("user32")] internal static extern nint GetForegroundWindow();
    [DllImport("user32")] internal static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32")] internal static extern bool IsIconic(nint hwnd);
    [DllImport("user32")] internal static extern bool GetWindowRect(nint hwnd, out Box box);
    [StructLayout(LayoutKind.Sequential)] internal struct Box { public int Left, Top, Right, Bottom; }
    [DllImport("user32")] internal static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32")] internal static extern bool UnregisterHotKey(nint hwnd, int id);
    [DllImport("user32")] internal static extern nint WindowFromPoint(System.Drawing.Point point);
    [DllImport("user32")] internal static extern nint GetAncestor(nint hwnd, uint flags);
    [DllImport("user32")] internal static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] internal static extern void mouse_event(uint flags, int x, int y, int data, nuint extra);
    [DllImport("user32")] internal static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    [DllImport("user32")] static extern nint GetDC(nint hwnd);
    [DllImport("user32")] static extern int ReleaseDC(nint hwnd, nint dc);
    [DllImport("user32")] static extern bool PrintWindow(nint hwnd, nint dc, uint flags);
    [DllImport("gdi32")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32")] static extern nint CreateCompatibleBitmap(nint dc, int w, int h);
    [DllImport("gdi32")] static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32")] static extern bool DeleteObject(nint obj);
    [DllImport("gdi32")] static extern bool DeleteDC(nint dc);

    internal static WindowRef[] Windows()
    {
        List<WindowRef> result = [];
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var pid);
            var title = new StringBuilder(300);
            if (pid != Environment.ProcessId && IsWindowVisible(h) && !IsIconic(h) && GetWindowText(h, title, 300) > 0)
                result.Add(new(h, title.ToString(), pid));
            return true;
        }, 0);
        return result.ToArray();
    }
    internal static string Snapshot(nint hwnd, Box box)
    {
        int w = box.Right - box.Left, h = box.Bottom - box.Top;
        if (w < 1 || h < 1 || (long)w * h > 18000000) throw new InvalidOperationException("Resize the selected window.");
        var dc = GetDC(0);
        var buffer = CreateCompatibleDC(dc);
        var bmp = CreateCompatibleBitmap(dc, w, h);
        var old = SelectObject(buffer, bmp);
        try
        {
            if (bmp == 0 || !PrintWindow(hwnd, buffer, 2)) throw new InvalidOperationException("Window capture failed.");
            SelectObject(buffer, old);
            var scale = Math.Min(1, 1120.0 / Math.Max(w, h));
            var source = Imaging.CreateBitmapSourceFromHBitmap(bmp, 0, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(Math.Max(1, (int)(w * scale)), Math.Max(1, (int)(h * scale))));
            var encoder = new JpegBitmapEncoder { QualityLevel = 72 };
            encoder.Frames.Add(BitmapFrame.Create(source));
            using var ms = new MemoryStream();
            encoder.Save(ms);
            return Convert.ToBase64String(ms.ToArray());
        }
        finally { SelectObject(buffer, old); DeleteObject(bmp); DeleteDC(buffer); ReleaseDC(0, dc); }
    }
}

public sealed class Desktop(WindowRef window, bool vision, Func<Step, Control?, string?, Task<bool>> approve) : IDesktop
{
    readonly Dictionary<int, (AutomationElement Element, Control Data)> elements = new();
    readonly nint hwnd = window.Handle;
    Win.Box bounds;
    string title = "";
    string? image;
    static readonly Dictionary<string, byte> Keys = new() { ["Tab"] = 9, ["ShiftTab"] = 9, ["Down"] = 40, ["Up"] = 38, ["Escape"] = 27, ["Enter"] = 13 };
    void Check()
    {
        Win.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid != window.Process || !Win.IsWindowVisible(hwnd) || Win.IsIconic(hwnd)) throw new InvalidOperationException("Window changed or minimized. Refresh the list.");
    }
    public Task<View> Inspect(CancellationToken token) => Task.Run(() =>
    {
        Check();
        elements.Clear();
        var root = AutomationElement.FromHandle(hwnd);
        title = root.Current.Name;
        if (!Win.GetWindowRect(hwnd, out bounds)) throw new InvalidOperationException("No window bounds.");
        var walker = TreeWalker.ControlViewWalker;
        int visited = 0;
        void Walk(AutomationElement parent, int depth)
        {
            if (depth > 30) return;
            for (var item = walker.GetFirstChild(parent); item != null; item = walker.GetNextSibling(item))
            {
                token.ThrowIfCancellationRequested();
                if (++visited > 550 || elements.Count >= 110) return;
                var info = item.Current;
                if (info.IsPassword) throw new InvalidOperationException("Password control detected. Complete sign-in manually.");
                string role = info.ControlType.ProgrammaticName.Split('.').Last();
                if (!info.IsOffscreen && info.IsEnabled && role is not ("Pane" or "Group" or "Custom" or "Window"))
                {
                    string name = info.Name ?? "";
                    bool empty = false;
                    if (role == "Edit" && item.TryGetCurrentPattern(ValuePattern.Pattern, out var raw))
                    {
                        var val = ((ValuePattern)raw).Current;
                        empty = !val.IsReadOnly && val.Value.Length == 0;
                    }
                    if (name.Length > 0 || role == "Edit")
                    {
                        int id = elements.Count + 1;
                        elements[id] = (item, new(id, role, name[..Math.Min(130, name.Length)], empty));
                    }
                }
                Walk(item, depth + 1);
            }
        }
        Walk(root, 0);
        token.ThrowIfCancellationRequested();
        image = vision ? Win.Snapshot(hwnd, bounds) : null;
        return new View(title, elements.Values.Select(e => e.Data).ToArray(), image);
    }, token);

    public Task<bool> Approve(Step step, Control? target, CancellationToken token) => approve(step, target, image);
    public async Task Execute(Step s, CancellationToken token)
    {
        Check();
        Win.SetForegroundWindow(hwnd);
        await Task.Delay(230, token);
        await Task.Run(() =>
        {
            Check();
            if (Win.GetForegroundWindow() != hwnd || AutomationElement.FromHandle(hwnd).Current.Name != title || !Win.GetWindowRect(hwnd, out var b) || !b.Equals(bounds))
                throw new InvalidOperationException("Focus or layout changed. Run again.");
            token.ThrowIfCancellationRequested();
            void Mouse(int x, int y)
            {
                if (x < b.Left || x >= b.Right || y < b.Top || y >= b.Bottom || !Win.SetCursorPos(x, y) || Win.GetAncestor(Win.WindowFromPoint(new(x, y)), 2) != hwnd)
                    throw new InvalidOperationException("Target is covered. Move DeskPilot away.");
                token.ThrowIfCancellationRequested();
                if (s.Action == "scroll") Win.mouse_event(0x800, 0, 0, s.Text == "up" ? 360 : -360, 0);
                else Win.mouse_event(6, 0, 0, 0, 0);
            }
            if (s.Action == "point" && Win.Snapshot(hwnd, bounds) != image)
                throw new InvalidOperationException("The image changed. Inspect again before clicking.");
            if (s.Action == "key")
            {
                var shift = s.Text == "ShiftTab";
                if (shift) Win.keybd_event(16, 0, 0, 0);
                Win.keybd_event(Keys[s.Text], 0, 0, 0);
                Win.keybd_event(Keys[s.Text], 0, 2, 0);
                if (shift) Win.keybd_event(16, 0, 2, 0);
                return;
            }
            if (s.Action is "point" or "scroll")
            {
                var x = s.Action == "point" ? s.X : 500;
                var y = s.Action == "point" ? s.Y : 500;
                Mouse(b.Left + (b.Right - b.Left) * x / 1000, b.Top + (b.Bottom - b.Top) * y / 1000);
                return;
            }
            var (item, data) = elements[s.Id];
            var info = item.Current;
            if (info.IsPassword || !info.IsEnabled || info.IsOffscreen || !info.Name.StartsWith(data.Name, StringComparison.Ordinal))
                throw new InvalidOperationException("Control changed. Inspect again.");
            if (s.Action == "set")
            {
                if (!item.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern))
                    throw new InvalidOperationException("This editor does not support setting a value. Enter it manually.");
                var vp = (ValuePattern)pattern;
                if (vp.Current.IsReadOnly || data.EmptyEditable && vp.Current.Value.Length > 0) throw new InvalidOperationException("Field changed.");
                token.ThrowIfCancellationRequested();
                vp.SetValue(s.Text);
                return;
            }
            var point = item.GetClickablePoint();
            Mouse((int)point.X, (int)point.Y);
        }, token);
    }
}
