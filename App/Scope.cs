using System.Diagnostics;
using System.Windows.Automation;
using System.Runtime.InteropServices;

namespace DeskPilot;

internal sealed record Scope(string Title, string Document, AutomationElement Root, Win.Box Surface)
{
    internal static string Runtime(AutomationElement element)
    {
        var id = element.GetRuntimeId();
        if (id is not { Length: > 0 }) throw new InvalidOperationException("Cannot identify this control. Inspect again.");
        return string.Join(".", id);
    }

    internal static string Field(AutomationElement element)
    {
        var info = element.Current;
        return System.Text.Json.JsonSerializer.Serialize(new object[] { Runtime(element), info.ProcessId,
            info.AutomationId, info.ControlType.Id, info.Name, Runtime(TreeWalker.ControlViewWalker.GetParent(element)) });
    }

    internal static Scope Read(WindowRef window)
    {
        var hwnd = window.Handle;
        Win.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid != window.Process || !Win.IsWindowVisible(hwnd)) throw new InvalidOperationException("Window closed or replaced. Refresh and choose it again.");
        if (Win.IsIconic(hwnd)) throw new InvalidOperationException("Restore the minimized window and inspect again.");
        if (!Win.GetWindowRect(hwnd, out var b)) throw new InvalidOperationException("Window geometry unavailable.");
        var title = Win.Title(hwnd);
        var root = AutomationElement.FromHandle(hwnd);
        using var process = Process.GetProcessById((int)pid);
        if (process.ProcessName.ToLowerInvariant() is not ("chrome" or "brave" or "msedge" or "firefox" or "vivaldi" or "opera"))
            return new(title, Runtime(root), root, b);
        var doc = root.FindFirst(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document),
            new PropertyCondition(AutomationElement.IsOffscreenProperty, false)));
        if (doc == null) throw new InvalidOperationException("Browser document unavailable. Wait for the page to load, then refresh and reselect.");
        var r = doc.Current.BoundingRectangle;
        if (r.IsEmpty) throw new InvalidOperationException("Browser page has no visible bounds.");
        var surface = new Win.Box { Left = Math.Max(b.Left,(int)Math.Ceiling(r.Left)), Top = Math.Max(b.Top,(int)Math.Ceiling(r.Top)),
            Right = Math.Min(b.Right,(int)Math.Floor(r.Right)), Bottom = Math.Min(b.Bottom,(int)Math.Floor(r.Bottom)) };
        if (surface.Bottom <= surface.Top || surface.Right <= surface.Left) throw new InvalidOperationException("Restore the browser page.");
        // The optional document address stays local. Never include it in provider payloads or logs.
        string address = doc.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern) ? ((ValuePattern)pattern).Current.Value : "";
        var key = System.Text.Json.JsonSerializer.Serialize(new object[] { Runtime(doc), doc.Current.ProcessId, doc.Current.Name, address });
        return new(title, key, doc, surface);
    }
    internal void Check(Scope current)
    {
        if (Title != current.Title || Document != current.Document)
            throw new TargetChanged("The active document changed. Automatic filling stopped. Refresh and reselect the intended page.");
    }
}
