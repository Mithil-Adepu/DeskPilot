using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskPilot;

public partial class MainWindow : Window
{
    static readonly string FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskPilot", "settings.dat");
    static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(45) };
    record Saved(string Key, string Model, string Facts, Dictionary<string, string> Tasks);
    Dictionary<string, string> tasks = new();
    CancellationTokenSource? running;
    TaskCompletionSource<bool>? pending;
    bool hotkey;
    public MainWindow()
    {
        InitializeComponent();
        Budget.ItemsSource = new[] { 1, 3, 5, 10, 20, 40 }; Budget.SelectedItem = 5;
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(h).AddHook(Hook);
            hotkey = Win.RegisterHotKey(h, 10, 3, 0x77);
            if (!hotkey) Status.Text = "Hotkey unavailable. Use the Stop button.";
        };
        Closed += (_, _) => { Cancel(); if (hotkey) Win.UnregisterHotKey(new WindowInteropHelper(this).Handle, 10); };
        Loaded += (_, _) => Refresh(this, new());
        try
        {
            if (File.Exists(FileName))
            {
                var bytes = ProtectedData.Unprotect(File.ReadAllBytes(FileName), null, DataProtectionScope.CurrentUser);
                var data = JsonSerializer.Deserialize<Saved>(bytes)!;
                Secret.Password = data.Key; Model.Text = data.Model; Facts.Text = data.Facts; tasks = data.Tasks;
                Routines.ItemsSource = tasks.Keys.ToArray();
            }
        }
        catch { Report("Unable to read saved settings. Check the Windows account."); }
        Settings.IsExpanded = Secret.Password.Length == 0;
    }
    nint Hook(nint hwnd, int message, nint w, nint l, ref bool handled)
    {
        if (message == 0x312 && w == 10) { Cancel(); handled = true; }
        return 0;
    }
    void Cancel() { running?.Cancel(); pending?.TrySetResult(false); }
    void OnStop(object sender, RoutedEventArgs args) => Cancel();
    void OnAllow(object sender, RoutedEventArgs args) => pending?.TrySetResult(true);
    void Refresh(object sender, RoutedEventArgs args)
    {
        var prior = Targets.SelectedItem;
        Targets.ItemsSource = Win.Windows(); Extra.ItemsSource = Targets.ItemsSource;
        Targets.SelectedItem = prior;
    }
    void Report(string text)
    {
        Log.AppendText(text + Environment.NewLine); Log.ScrollToEnd();
    }
    void SaveSettings(object sender, RoutedEventArgs args)
    {
        try
        {
            var data = new Saved(Secret.Password.Trim(), Model.Text.Trim(), Facts.Text, tasks);
            var bytes = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(data), null, DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
            File.WriteAllBytes(FileName + ".tmp", bytes);
            File.Move(FileName + ".tmp", FileName, true);
            Report("Saved for this Windows user.");
        }
        catch { Report("Could not save settings."); }
    }
    void SaveRoutine(object sender, RoutedEventArgs args)
    {
        var name = Routines.Text.Trim();
        if (name.Length == 0 || Goal.Text.Trim().Length == 0) { Report("Type a task name and a goal first."); return; }
        tasks[name] = Goal.Text;
        Routines.ItemsSource = tasks.Keys.ToArray();
        Routines.SelectedItem = name;
        SaveSettings(sender, args);
    }
    void LoadRoutine(object sender, System.Windows.Controls.SelectionChangedEventArgs args)
    {
        if (Routines.SelectedItem is string name && tasks.TryGetValue(name, out var goal)) Goal.Text = goal;
    }
    void RemoveRoutine(object sender, RoutedEventArgs args)
    {
        if (!tasks.Remove(Routines.Text)) return;
        Routines.ItemsSource = tasks.Keys.ToArray(); Routines.Text = "";
        SaveSettings(sender, args);
    }
    void Forget(object sender, RoutedEventArgs args)
    {
        if (MessageBox.Show("Erase tasks, context and key?", "DeskPilot", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        try { File.Delete(FileName); File.Delete(FileName + ".tmp"); } catch { Report("Could not remove saved data."); return; }
        Secret.Clear(); Facts.Clear(); tasks.Clear(); Routines.ItemsSource = null; Routines.Text = ""; Goal.Clear(); Log.Clear();
    }
    void PreviewPoint(string base64, int x, int y)
    {
        using var stream = new MemoryStream(Convert.FromBase64String(base64));
        var bmp = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            var bounds = new Rect(0, 0, bmp.PixelWidth, bmp.PixelHeight);
            dc.DrawImage(bmp, bounds);
            dc.PushClip(new RectangleGeometry(bounds));
            var center = new Point(bounds.Width * x / 1000, bounds.Height * y / 1000);
            dc.DrawEllipse(null, new Pen(Brushes.White, 9), center, 17, 17);
            dc.DrawEllipse(null, new Pen(Brushes.Red, 5), center, 17, 17);
            dc.DrawEllipse(Brushes.Red, null, center, 3, 3);
            dc.Pop();
        }
        ClickPreview.Source = new DrawingImage(group);
        ClickPreview.Visibility = Visibility.Visible;
    }
    async Task<bool> Confirm(WindowRef current, Step s, Control? target, string? image)
    {
        if (running?.IsCancellationRequested != false) return false;
        pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Details.Text = $"{current}\n{s.Action} · {target?.Name} {s.Text}" + (s.Action == "point" ? $" ({s.X}, {s.Y})" : "") + "\n" + s.Reason;
        if (s.Action == "point" && image != null) PreviewPoint(image, s.X, s.Y);
        Approval.Visibility = Visibility.Visible; Activate();
        try { return await pending.Task; }
        finally { Approval.Visibility = Visibility.Collapsed; Details.Clear(); ClickPreview.Visibility = Visibility.Collapsed; ClickPreview.Source = null; pending = null; }
    }
    void Preview(object sender, RoutedEventArgs args) => Start(true);
    void Run(object sender, RoutedEventArgs args) => Start(false);
    async void Start(bool preview)
    {
        if (running != null) return;
        if (Targets.SelectedItem is not WindowRef target) { Report("Choose an open, non-minimized window."); return; }
        if (!preview && string.IsNullOrWhiteSpace(Secret.Password)) { Settings.IsExpanded = true; Report("Enter a Gemini key first."); return; }
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        running = cts; Stop.IsEnabled = true; Editor.IsEnabled = false; Log.Clear();
        Status.Text = preview ? "Local inspection" : "Running · " + (hotkey ? "Ctrl + Alt + F8 to stop" : "Use Stop to cancel");
        using var registration = cts.Token.Register(() => pending?.TrySetCanceled());
        try
        {
            var approved = new[] { target }.Concat(Extra.SelectedItems.Cast<WindowRef>()).Distinct().ToArray();
            if (approved.Length > 5) { Report("Choose at most five windows."); return; }
            var desktop = new Workspace(approved.Select(w => (w.Title, (IDesktop)new Desktop(w, !preview && Vision.IsChecked == true, (step, control, image) => Confirm(w, step, control, image)))).ToArray(), Report);
            if (preview)
            {
                var view = await desktop.Inspect(cts.Token);
                MessageBox.Show(this, string.Join("\n", view.Controls.Take(30).Select(c => $"{c.Id}. {c.Role} · {c.Name}")), "First 30 controls · local only");
                Report($"Found {view.Controls.Length} controls. No network request.");
            }
            else
            {
                var job = new Job(Goal.Text, Include.IsChecked == true ? Facts.Text : "", (int)Budget.SelectedItem, Auto.IsChecked == true);
                var planner = new Gemini(Http, Secret.Password.Trim(), Model.Text.Trim());
                Report(await Agent.Run(job, desktop, planner, Report, cts.Token));
            }
        }
        catch (OperationCanceledException) { Report("Run stopped or timed out."); }
        catch (Exception ex) { Report(ex is InvalidOperationException or InvalidDataException or HttpRequestException or ArgumentException ? ex.Message : "Stopped safely. Check the window, key and network."); }
        finally { running = null; Stop.IsEnabled = false; Editor.IsEnabled = true; Status.Text = "Idle · review the result"; }
    }
}
