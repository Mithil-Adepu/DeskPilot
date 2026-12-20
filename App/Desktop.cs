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
    public override string ToString() => $"{Title} · #{Handle:X}";
}
internal static class Win
{
    [DllImport("user32")] internal static extern bool IsWindowEnabled(nint hwnd);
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
    [DllImport("user32")] static extern nint GetDC(nint hwnd);
    [DllImport("user32")] static extern int ReleaseDC(nint hwnd, nint dc);
    [DllImport("user32")] static extern bool PrintWindow(nint hwnd, nint dc, uint flags);
    [DllImport("gdi32")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32")] static extern nint CreateCompatibleBitmap(nint dc, int w, int h);
    [DllImport("gdi32")] static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32")] static extern bool DeleteObject(nint obj);
    [DllImport("gdi32")] static extern bool DeleteDC(nint dc);

    internal static string Title(nint hwnd)
    {
        var text = new StringBuilder(300);
        GetWindowText(hwnd, text, text.Capacity);
        return text.ToString();
    }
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
    internal static string Snapshot(nint hwnd, Box box) => Snapshot(hwnd, box, out _, out _);
    internal static string Snapshot(nint hwnd, Box box, out int width, out int height)
    {
        if (!GetWindowRect(hwnd, out var outer)) throw new InvalidOperationException("Window moved.");
        int w = outer.Right - outer.Left, h = outer.Bottom - outer.Top;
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
            var crop = new Int32Rect(box.Left - outer.Left, box.Top - outer.Top, box.Right - box.Left, box.Bottom - box.Top);
            var full = Imaging.CreateBitmapSourceFromHBitmap(bmp, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            BitmapSource source = new CroppedBitmap(full, crop);
            if (scale < 1) source = new TransformedBitmap(source, new System.Windows.Media.ScaleTransform(scale, scale));
            width = source.PixelWidth; height = source.PixelHeight;
            var encoder = new JpegBitmapEncoder { QualityLevel = 72 };
            encoder.Frames.Add(BitmapFrame.Create(source));
            using var ms = new MemoryStream();
            encoder.Save(ms);
            return Convert.ToBase64String(ms.GetBuffer(), 0, checked((int)ms.Length));
        }
        finally { SelectObject(buffer, old); DeleteObject(bmp); DeleteDC(buffer); ReleaseDC(0, dc); }
    }
}

public sealed class Desktop(WindowRef window, bool vision, Func<Proposal[], string?, Task<Decision>> review) : IDesktop
{
    readonly Dictionary<int, (AutomationElement Element, Control Data)> elements = new();
    readonly nint hwnd = window.Handle;
    Win.Box bounds;
    internal Action<string>? Metric { get; init; }
    Scope? binding;
    Win.Box surface;
    internal Desktop Bind(Scope selected) { binding = selected; return this; }
    Scope Current(bool geometry = false)
    {
        var live = Scope.Read(window);
        if (window.Title != live.Identity.Title) throw new TargetChanged("Window title changed. Refresh and select the intended page again.");
        (binding ??= live).Check(live);
        if (geometry && (!Win.GetWindowRect(hwnd, out var box) || !bounds.Equals(box) || !surface.Equals(live.Surface)))
            throw new StaleView("Window or document moved or resized. Inspect again.");
        return live;
    }
    string? image;
    void Check()
    {
        Win.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid != window.Process || !Win.IsWindowVisible(hwnd) || Win.IsIconic(hwnd)) throw new InvalidOperationException("Window changed or minimized. Refresh the list.");
    }
    public Task<View> Inspect(CancellationToken token) => Task.Run(() =>
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Check();
        elements.Clear();
        var active = Current();
        var root = active.Root;
        surface = active.Surface;
        var title = active.Identity.Title;
        if (!Win.GetWindowRect(hwnd, out bounds)) throw new InvalidOperationException("No window bounds.");
        var walker = TreeWalker.ControlViewWalker;
        // Batch cross-process metadata for this observation only. Execution always reads Current.
        var cache = new CacheRequest { TreeScope = TreeScope.Element };
        foreach (var property in new[] { AutomationElement.NameProperty, AutomationElement.ControlTypeProperty, AutomationElement.AutomationIdProperty, AutomationElement.ProcessIdProperty,
            AutomationElement.IsEnabledProperty, AutomationElement.IsPasswordProperty, AutomationElement.IsOffscreenProperty })
            cache.Add(property);
        int visited = 0; bool clipped = false;
        void Walk(AutomationElement parent, int depth)
        {
            if (depth > 30) { clipped = true; return; }
            string? parentId = null;
            for (var item = walker.GetFirstChild(parent, cache); item != null; item = walker.GetNextSibling(item, cache))
            {
                token.ThrowIfCancellationRequested();
                if (++visited > 550 || elements.Count >= 110) return;
                var info = item.Cached;
                if (info.IsPassword) throw new InvalidOperationException("Password control detected. Complete sign-in manually.");
                string role = info.ControlType.ProgrammaticName.Split('.').Last();
                if (!info.IsOffscreen && role is not ("Pane" or "Group" or "Custom" or "Window"))
                {
                    string name = info.Name ?? "";
                    string? state = null;
                    if (role == "CheckBox" && item.TryGetCurrentPattern(TogglePattern.Pattern, out var check)) state = ((TogglePattern)check).Current.ToggleState.ToString();
                    if (role is "ListItem" or "RadioButton" or "TabItem" && item.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var selected)) state = ((SelectionItemPattern)selected).Current.IsSelected ? "selected" : "not selected";
                    bool empty = false; string? observed = null;
                    string[] options = Array.Empty<string>();
                    if (role == "ComboBox" && item.TryGetCurrentPattern(SelectionPattern.Pattern, out var selection))
                    {
                        var selectedItems = ((SelectionPattern)selection).Current.GetSelection();
                        if (selectedItems.Length <= 1 && !((SelectionPattern)selection).Current.CanSelectMultiple)
                        {
                            observed = selectedItems.FirstOrDefault()?.Current.Name ?? "";
                            if (item.TryGetCurrentPattern(ValuePattern.Pattern, out var cv) && ((ValuePattern)cv).Current.Value is { Length: > 0 } text)
                                observed = text;
                            state = observed.Length == 0 ? "empty" : "filled";
                            if (state == "empty") options = Choices(item).Select(o => o.Current.Name).ToArray();
                        }
                    }
                    if (role == "Edit" && item.TryGetCurrentPattern(ValuePattern.Pattern, out var raw))
                    {
                        var val = ((ValuePattern)raw).Current;
                        observed = val.Value; empty = info.IsEnabled && !val.IsReadOnly && observed.Length == 0;
                        state = val.IsReadOnly ? "read only" : empty ? "empty" : "filled";
                    }
                    if (role == "Edit" && observed == null) state = "unsupported";
                    if (!info.IsEnabled) state = "disabled";
                    if (name.Length > 130 && role == "Edit") clipped = true;
                    if (name.Length > 0 || role == "Edit")
                    {
                        int id = elements.Count + 1;
                        elements[id] = (item, new(id, role, name[..Math.Min(130, name.Length)], empty, state)
                        { Identity = Scope.Field(item, info, parentId ??= Scope.Runtime(parent)), LocalValue = observed, Options = options });
                    }
                }
                if (visited >= 550 || elements.Count >= 110) return;
                Walk(item, depth + 1);
                if (visited >= 550 || elements.Count >= 110) return;
            }
        }
        Walk(root, 0);
        token.ThrowIfCancellationRequested();
        int width = 0, height = 0;
        Metric?.Invoke($"Inspection {watch.ElapsedMilliseconds} ms");
        watch.Restart();
        image = vision ? Win.Snapshot(hwnd, surface, out width, out height) : null;
        if (vision) Metric?.Invoke($"Capture and encode {watch.ElapsedMilliseconds} ms");
        Current(true);
        return new View(title, elements.Values.Select(e => e.Data).ToArray(), image, Width: width, Height: height, Browser: active.Browser, Truncated: clipped || visited >= 550 || elements.Count >= 110);
    }, token);

    public async Task<Decision> Review(Proposal[] proposals, CancellationToken token)
    {
        await Task.Run(() => Current(true), token);
        token.ThrowIfCancellationRequested();
        return await review(proposals, image);
    }
    void Guard(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Current(true);
        if (Win.GetForegroundWindow() != hwnd) throw new InvalidOperationException("Lost foreground focus. Bring the target forward and retry.");
        token.ThrowIfCancellationRequested();
    }

    static AutomationElement[] Choices(AutomationElement item) =>
        item.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem))
            .Cast<AutomationElement>().Take(100).ToArray();
    public async Task Execute(Step s, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Check();
        var activation = System.Diagnostics.Stopwatch.StartNew();
        Win.SetForegroundWindow(hwnd);
        for (int i = 0; i < 20 && Win.GetForegroundWindow() != hwnd; i++) await Task.Delay(25, token);
        Metric?.Invoke($"Activation {activation.ElapsedMilliseconds} ms");
        await Task.Run(async () =>
        {
            Guard(token);
            if (s.Action is "key" or "type") { Input.Keyboard(hwnd, s, token, binding!.Root); return; }
            if (s.Action is "point" or "scroll" or "right" or "move" or "double" or "drag")
            {
                Input.Mouse(hwnd, surface, s, image, token);
                return;
            }
            var (item, data) = elements[s.Id];
            StaleView Changed(string reason) => new($"The {data.Name} control {reason}. No input sent. Inspect again.");
            try
            {
                if (item.Current.IsPassword || item.Current.IsOffscreen || Scope.Field(item) != data.Identity)
                    throw Changed("changed");
                if (!item.Current.IsEnabled) throw Changed("is disabled");
                if (s.Action == "choose")
                {
                    Guard(token);
                    Action send;
                    Func<bool> matches;
                    if (data.Role == "CheckBox" && item.TryGetCurrentPattern(TogglePattern.Pattern, out var toggle))
                    {
                        var check = (TogglePattern)toggle;
                        if (check.Current.ToggleState != ToggleState.Off) throw Changed("changed state");
                        send = check.Toggle;
                        matches = () => check.Current.ToggleState == ToggleState.On;
                    }
                    else if (data.Role == "RadioButton" && item.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var radio))
                    {
                        var option = (SelectionItemPattern)radio;
                        if (option.Current.IsSelected) throw Changed("is already selected");
                        send = option.Select;
                        matches = () => option.Current.IsSelected;
                    }
                    else if (data.Role == "ComboBox" && item.TryGetCurrentPattern(SelectionPattern.Pattern, out var combo))
                    {
                        var list = (SelectionPattern)combo;
                        var options = Choices(item).Where(o => o.Current.Name == s.Text).ToArray();
                        if (options.Length != 1 || !options[0].Current.IsEnabled || list.Current.CanSelectMultiple ||
                            list.Current.GetSelection().Any(o => o.Current.Name.Length != 0) ||
                            item.TryGetCurrentPattern(ValuePattern.Pattern, out var val) && ((ValuePattern)val).Current.Value.Length > 0 ||
                            !options[0].TryGetCurrentPattern(SelectionItemPattern.Pattern, out var selection))
                            throw Changed("no longer offers a unique empty choice");
                        send = ((SelectionItemPattern)selection).Select;
                        matches = () => list.Current.GetSelection() is [var entry] && entry.Current.Name == s.Text;
                    }
                    else throw Changed("needs manual selection");
                    Guard(token);
                    await Settlement.Verify(send, () =>
                    {
                        Guard(token);
                        if (Scope.Field(item) != data.Identity) return Readback.Replaced;
                        return matches() ? Readback.Verified : Readback.Different;
                    }, token);
                    return;
                }
                if (s.Action == "set")
                {
                    if (!item.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern)) throw Changed("does not support direct editing");
                    var vp = (ValuePattern)pattern;
                    if (vp.Current.IsReadOnly) throw Changed("is read only");
                    Guard(token);
                    if (vp.Current.Value != data.LocalValue) throw Changed("has a new value");
                    string aid = item.Current.AutomationId;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    int reads = 0;
                    await Settlement.Verify(() => vp.SetValue(s.Text), () =>
                    {
                        Guard(token);
                        // Refresh the COM reference on a delayed observation only. Never mutate the replacement.
                        var candidate = item;
                        if (reads++ > 0 && !string.IsNullOrEmpty(aid))
                        {
                            var matches = Current(true).Root.FindAll(TreeScope.Descendants,
                                new PropertyCondition(AutomationElement.AutomationIdProperty, aid));
                            if (matches.Count != 1) return Readback.Replaced;
                            candidate = matches[0];
                        }
                        if (candidate.Current.IsPassword || Scope.Field(candidate) != data.Identity) return Readback.Replaced;
                        var value = ((ValuePattern)candidate.GetCurrentPattern(ValuePattern.Pattern)).Current.Value;
                        var evidence = value == s.Text ? Readback.Verified : string.IsNullOrEmpty(value) ? Readback.Empty : Readback.Different;
                        Metric?.Invoke($"Read {reads} at {watch.ElapsedMilliseconds} ms · {evidence}");
                        return evidence;
                    }, token);
                    return;
                }
                var point = item.GetClickablePoint();
                Guard(token);
                Input.Mouse(hwnd, surface, s, image, token, point);
            }
            catch (ElementNotAvailableException) { throw Changed("was replaced"); }
            catch (COMException) { throw Changed("is unavailable"); }
        }, token);
    }
}
