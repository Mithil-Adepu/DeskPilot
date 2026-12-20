using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;

namespace DeskPilot;

internal static class Input
{
    // x64 INPUT contains a four-byte discriminator, padding, and a 32-byte native union.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Native
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Virtual;
        [FieldOffset(10)] public ushort Scan;
        [FieldOffset(12)] public uint KeyFlags;
        [FieldOffset(16)] public int Data;
        [FieldOffset(20)] public uint PointerFlags;
    }
    [DllImport("user32", SetLastError = true)]
    static extern uint SendInput(uint count, Native[] input, int size);
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    static void Send(params Native[] events)
    {
        if (IntPtr.Size != 8 || SendInput((uint)events.Length, events, Marshal.SizeOf<Native>()) != events.Length)
            throw new InvalidOperationException("Windows did not allow this input. Check the active application.");
    }
    static void Guard(nint hwnd, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (Win.GetForegroundWindow() != hwnd || new[] { 16, 17, 18, 91, 92 }.Any(k => GetAsyncKeyState(k) < 0))
            throw new InvalidOperationException("Focus or held modifiers changed. Release the keys and retry.");
    }
    static readonly Dictionary<string, ushort> Keys = new()
    {
        ["NextTab"] = 9,
        ["PreviousTab"] = 9,
        ["Tab"] = 9,
        ["ShiftTab"] = 9,
        ["Down"] = 40,
        ["Up"] = 38,
        ["Left"] = 37,
        ["Right"] = 39,
        ["Escape"] = 27,
        ["Enter"] = 13,
        ["Space"] = 32,
        ["Home"] = 36,
        ["End"] = 35,
        ["PageUp"] = 33,
        ["PageDown"] = 34,
        ["SelectAll"] = 65,
        ["Find"] = 70
    };
    static bool InScope(AutomationElement item, AutomationElement root)
    {
        for (int depth = 0; item != null && depth <= 64; depth++)
        {
            if (Automation.Compare(item, root)) return true;
            item = TreeWalker.RawViewWalker.GetParent(item);
        }
        return false;
    }
    public static void Keyboard(nint hwnd, Step step, CancellationToken token, AutomationElement root)
    {
        Guard(hwnd, token);
        var item = AutomationElement.FocusedElement ?? throw new InvalidOperationException("No focused control.");
        if (!InScope(item, root)) throw new InvalidOperationException("Keyboard focus is outside the selected document. Refocus it manually and inspect again.");
        var info = item.Current;
        if (info.IsPassword || (info.ControlType != ControlType.Edit && info.ControlType != ControlType.Document && step.Action == "type"))
            throw new InvalidOperationException("Select a plain, non-password text editor first.");
        if (step.Action == "key")
        {
            var code = Keys[step.Text];
            ushort modifier = step.Text switch { "ShiftTab" => 16, "SelectAll" or "Find" or "NextTab" or "PreviousTab" => 17, _ => 0 };
            var events = new List<Native>();
            void Key(ushort vk, bool up) => events.Add(new Native { Type = 1, Virtual = vk, KeyFlags = (up ? 2u : 0) | (vk is >= 33 and <= 40 ? 1u : 0) });
            if (modifier != 0) Key(modifier, false);
            if (step.Text == "PreviousTab") Key(16, false);
            Key(code, false); Key(code, true);
            if (step.Text == "PreviousTab") Key(16, true);
            if (modifier != 0) Key(modifier, true);
            if (!Automation.Compare(item, AutomationElement.FocusedElement) || item.Current.IsPassword)
                throw new InvalidOperationException("Keyboard focus changed during review.");
            Guard(hwnd, token);
            Send(events.ToArray());
            return;
        }
        // Never put task text into the shared clipboard. Send UTF-16 input in short, focus-checked chunks.
        foreach (var block in step.Text.Chunk(32))
        {
            if (!Automation.Compare(item, AutomationElement.FocusedElement) || item.Current.IsPassword)
                throw new InvalidOperationException("Typing stopped after a focus change.");
            Guard(hwnd, token);
            Send(block.SelectMany(ch => new Native[] { new() { Type = 1, Scan = ch, KeyFlags = 4 }, new() { Type = 1, Scan = ch, KeyFlags = 6 } }).ToArray());
        }
    }
    static bool Match(string original, string current, int x, int y)
    {
        if (original == current) return true;
        static byte[] Crop(string encoded, int x, int y)
        {
            using var stream = new MemoryStream(Convert.FromBase64String(encoded));
            var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            var gray = new FormatConvertedBitmap(frame, PixelFormats.Gray8, null, 0);
            int size = Math.Min(60, Math.Min(gray.PixelWidth, gray.PixelHeight));
            var rect = new System.Windows.Int32Rect(Math.Clamp(x * gray.PixelWidth / 1000 - size / 2, 0, gray.PixelWidth - size),
                Math.Clamp(y * gray.PixelHeight / 1000 - size / 2, 0, gray.PixelHeight - size), size, size);
            var buffer = new byte[size * size];
            gray.CopyPixels(rect, buffer, size, 0);
            return buffer;
        }
        var left = Crop(original, x, y);
        var right = Crop(current, x, y);
        return left.Length == right.Length && left.Zip(right, (a, b) => Math.Abs(a - b) > 22).Count(changed => changed) <= left.Length / 50;
    }
    public static void Mouse(nint hwnd, Win.Box b, Step step, string? before, CancellationToken token, System.Windows.Point? controlPoint = null)
    {
        var x = step.X < 0 ? 500 : step.X;
        var y = step.Y < 0 ? 500 : step.Y;
        if (step.X >= 0 && controlPoint == null)
        {
            var after = Win.Snapshot(hwnd, b);
            if (before == null || !Match(before, after, x, y) || step.Path is { Length: > 0 } path && !Match(before, after, path[^1].X, path[^1].Y))
                throw new StaleView("Pointer target changed before input.");
        }
        void Move(int px, int py)
        {
            Guard(hwnd, token);
            if (px < b.Left || px >= b.Right || py < b.Top || py >= b.Bottom ||
                Win.GetAncestor(Win.WindowFromPoint(new(px, py)), 2) != hwnd || !Win.SetCursorPos(px, py))
                throw new InvalidOperationException("Pointer target is covered or outside the approved window.");
        }
        void Position(int a, int c) => Move(b.Left + (b.Right - b.Left) * a / 1000, b.Top + (b.Bottom - b.Top) * c / 1000);
        if (controlPoint is { } point) Move((int)point.X, (int)point.Y); else Position(x, y);
        Guard(hwnd, token);
        switch (step.Action)
        {
            case "move": return;
            case "scroll": Send(new Native { PointerFlags = 0x800, Data = (step.Text == "up" ? 1 : -1) * step.Distance }); return;
            case "drag":
                Send(new Native { PointerFlags = 2 });
                try
                {
                    foreach (var p in step.Path!.Skip(1)) { Thread.Sleep(12); Position(p.X, p.Y); }
                }
                finally { Send(new Native { PointerFlags = 4 }); }
                return;
            case "right": Send(new Native { PointerFlags = 8 }, new Native { PointerFlags = 16 }); return;
            case "point":
            case "click":
            case "double":
                var pair = new Native[] { new() { PointerFlags = 2 }, new() { PointerFlags = 4 } };
                Send(step.Action == "double" ? [.. pair, .. pair] : pair); return;
            default: throw new InvalidOperationException("Unknown pointer action.");
        }
    }
}
