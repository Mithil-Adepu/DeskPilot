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
    record Saved(string Key, string Model, string Facts, Dictionary<string, string> Tasks, string? OpenKey = null, string? OpenName = null);
    Dictionary<string, string> tasks = new();
    CancellationTokenSource? running;
    TaskCompletionSource<Decision>? pending;
    TaskCompletionSource<bool>? pauseGate;
    bool hotkey;
    readonly Dictionary<WindowRef, Task<Scope>> selections = new();
    void PinSelection()
    {
        var chosen = Extra.SelectedItems.Cast<WindowRef>().ToHashSet();
        if (Targets.SelectedItem is WindowRef first) chosen.Add(first);
        foreach (var w in selections.Keys.Except(chosen).ToArray()) selections.Remove(w);
        foreach (var w in chosen)
            if (!selections.ContainsKey(w)) selections[w] = Task.Run(() => Scope.Read(w));
    }
    void UpdateProvider()
    {
        int mode = Provider.SelectedIndex;
        GeminiConfig.Visibility = mode == 0 ? Visibility.Visible : Visibility.Collapsed;
        OpenConfig.Visibility = mode == 1 ? Visibility.Visible : Visibility.Collapsed;
        MoreWindows.Visibility = mode != 2 ? Visibility.Visible : Visibility.Collapsed;
        Extra.UnselectAll();
        Auto.IsEnabled = mode != 1; Auto.IsChecked = false;
        Include.IsEnabled = mode != 2; Include.IsChecked = false;
        Vision.IsEnabled = mode != 2; Vision.IsChecked = false;
        Settings.IsExpanded = mode switch { 0 => Secret.Password.Length == 0, 1 => OpenSecret.Password.Length == 0, _ => false };
        Privacy.Text = mode switch
        {
            1 => "Paid API · requires window images. OpenAI receives the task, selected titles and screenshots, and stores response state. Use a clean window.",
            2 => "No network. Enter one Field name = value per line. Use the exact field names shown by Inspect locally. Only empty fields are filled.",
            _ => "Gemini receives your task, selected titles, visible labels and recent actions. Images are optional. Keep sensitive data out of view."
        };
    }
    void OnPause(object sender, RoutedEventArgs args)
    {
        if (pauseGate == null)
        {
            pauseGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Status.Text = "Pause requested · finishes the current operation";
            Pause.Content = "Resume"; ReviewButtons();
        }
        else
        {
            pauseGate.TrySetResult(true); pauseGate = null;
            Status.Text = "Running"; Pause.Content = "Pause"; ReviewButtons();
        }
    }
    async Task Checkpoint(CancellationToken token)
    {
        while (pauseGate is { } gate)
        {
            Status.Text = "Paused · stop to change the task";
            await gate.Task.WaitAsync(token);
        }
    }
    public MainWindow(bool smoke = false)
    {
        InitializeComponent();
        Targets.SelectionChanged += (_,_) => { Auto.IsChecked=false; PinSelection(); };
        Extra.SelectionChanged += (_,_) => PinSelection();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width); Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Budget.ItemsSource = new[] { 1, 3, 5, 10, 20, 40 }; Budget.SelectedItem = 5;
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(h).AddHook(Hook);
            hotkey = Win.RegisterHotKey(h, 10, 3, 0x77);
            if (!hotkey) Status.Text = "Hotkey unavailable. Use the Stop button.";
        };
        Closed += (_, _) => { Cancel(); if (hotkey) Win.UnregisterHotKey(new WindowInteropHelper(this).Handle, 10); };
        if (!smoke) Loaded += (_, _) => Refresh(this, new());
        try
        {
            if (!smoke && File.Exists(FileName))
            {
                var bytes = ProtectedData.Unprotect(File.ReadAllBytes(FileName), null, DataProtectionScope.CurrentUser);
                var data = JsonSerializer.Deserialize<Saved>(bytes)!;
                OpenSecret.Password = data.OpenKey ?? ""; OpenModel.Text = data.OpenName ?? "gpt-5.4"; Secret.Password = data.Key; Model.Text = data.Model; Facts.Text = data.Facts; tasks = data.Tasks;
                Routines.ItemsSource = tasks.Keys.ToArray();
            }
        }
        catch { Report("Unable to read saved settings. Check the Windows account."); }
        Provider.SelectionChanged += (_, _) => UpdateProvider(); Provider.SelectedIndex = 0;
    }
    nint Hook(nint hwnd, int message, nint w, nint l, ref bool handled)
    {
        if (message == 0x312 && w == 10) { Cancel(); handled = true; }
        return 0;
    }
    void Cancel() { running?.Cancel(); pending?.TrySetResult(new(false)); }
    void OnStop(object sender, RoutedEventArgs args) => Cancel();
    void OnAllow(object sender, RoutedEventArgs args) => pending?.TrySetResult(new(true));
    void Refresh(object sender, RoutedEventArgs args)
    {
        var prior = Targets.SelectedItem;
        selections.Clear();
        Targets.ItemsSource = Win.Windows(); Extra.ItemsSource = Targets.ItemsSource;
        Targets.SelectedItem = prior; PinSelection(); Auto.IsChecked = false;
    }
    void Report(string text)
    {
        Log.AppendText(text + Environment.NewLine); Log.ScrollToEnd();
    }
    void SaveSettings(object sender, RoutedEventArgs args)
    {
        try
        {
            var data = new Saved(Secret.Password.Trim(), Model.Text.Trim(), Facts.Text, tasks, OpenSecret.Password.Trim(), OpenModel.Text.Trim());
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
        OpenSecret.Clear(); Secret.Clear(); Tree.Clear(); ClickPreview.Source = null; Facts.Clear(); tasks.Clear(); Routines.ItemsSource = null; Routines.Text = ""; Goal.Clear(); Expected.Clear(); Log.Clear(); ScreenTitle.Text = "Observation"; Indicator.Text = "";
    }
    void Render(View view)
    {
        ScreenTitle.Text = $"Active {view.ActiveId} · {view.Window}";
        Indicator.Text = $"{view.Controls.Length} controls" + (view.Truncated ? " · partial view" : "");
        Tree.Text = string.Join("\n", view.Controls.Select(c => $"{c.Id,3}   {c.Role,-12}  {c.Name} {(c.State is null ? "" : " · " + c.State)}"));
        if (view.Image != null) PreviewPoint(view.Image, -1, -1);
        else { ClickPreview.Visibility = Visibility.Collapsed; Tree.Visibility = Visibility.Visible; }
    }
    void PreviewPoint(string base64, int x, int y, Pixel[]? path = null)
    {
        using var stream = new MemoryStream(Convert.FromBase64String(base64));
        var bmp = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            var bounds = new Rect(0, 0, bmp.PixelWidth, bmp.PixelHeight);
            dc.DrawImage(bmp, bounds);
            if (x >= 0)
            {
                dc.PushClip(new RectangleGeometry(bounds));
                if (path != null) for (int j = 1; j < path.Length; j++)
                {
                    Point P(Pixel p) => new(bounds.Width * p.X / 1000, bounds.Height * p.Y / 1000);
                    dc.DrawLine(new Pen(Brushes.OrangeRed, 5), P(path[j - 1]), P(path[j]));
                }
                var center = new Point(bounds.Width * x / 1000, bounds.Height * y / 1000);
                dc.DrawEllipse(null, new Pen(Brushes.White, 9), center, 17, 17);
                dc.DrawEllipse(null, new Pen(Brushes.Red, 5), center, 17, 17);
                dc.DrawEllipse(Brushes.Red, null, center, 3, 3);
                dc.Pop();
            }
        }
        Tree.Visibility = Visibility.Collapsed; ClickPreview.Source = new DrawingImage(group);
        ClickPreview.Visibility = Visibility.Visible;
    }
    void ReviewButtons()
    {
        bool corrected = !string.IsNullOrWhiteSpace(Correction.Text);
        Allow.IsEnabled = !corrected && pauseGate == null;
        Revise.IsEnabled = corrected && pauseGate == null;
    }
    void EditCorrection(object sender, System.Windows.Controls.TextChangedEventArgs args)
    {
        if (IsLoaded) ReviewButtons();
    }
    void OnRevise(object sender, RoutedEventArgs args) => pending?.TrySetResult(new(false, Correction.Text));
    async Task<Decision> Confirm(WindowRef current, Proposal[] proposals, string? image)
    {
        if (running?.IsCancellationRequested != false) return new(false);
        pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var s = proposals[0].Step;
        ApprovalTitle.Text = proposals.Length == 1 ? "Review the next action" : $"Review {proposals.Length} actions together";
        Allow.Content = proposals.Length == 1 ? "Allow once" : $"Allow all {proposals.Length}";
        Details.Text = current + "\n" + string.Join("\n", proposals.Select((p, i) =>
            $"{i + 1}. {p.Step.Action} · {p.Target?.Name} {p.Step.Text}" +
            (p.Step.X >= 0 ? $" ({p.Step.X}, {p.Step.Y})" : "") + " · " + p.Step.Reason));
        Details.ScrollToHome();
        Steer.Visibility = Provider.SelectedIndex == 2 ? Visibility.Collapsed : Visibility.Visible;
        Correction.Clear();
        ReviewButtons();
        if (s.X >= 0 && image != null) PreviewPoint(image, s.X, s.Y, s.Path);
        Approval.Visibility = Visibility.Visible; Activate();
        try { return await pending.Task; }
        finally { Approval.Visibility = Visibility.Collapsed; Details.Clear(); Correction.Clear(); pending = null; }
    }
    void Preview(object sender, RoutedEventArgs args) => Start(true);
    void Run(object sender, RoutedEventArgs args) => Start(false);
    async void Start(bool preview)
    {
        if (running != null) return;
        if (Targets.SelectedItem is not WindowRef target) { Report("Choose an open, non-minimized window."); return; }
        int mode = Provider.SelectedIndex;
        if (!preview && mode != 2 && string.IsNullOrWhiteSpace(mode == 0 ? Secret.Password : OpenSecret.Password)) { Settings.IsExpanded = true; Report("Enter the selected provider’s key first."); return; }
        if (!preview && mode == 1)
        {
            if (Vision.IsChecked != true) { Report("Check Send window images to use OpenAI."); return; }
            if (MessageBox.Show(this, "This run sends screenshots to the paid OpenAI API and uses server-side response history. Continue?", "OpenAI computer use", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        }
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        running = cts; Pause.IsEnabled = !preview; Stop.IsEnabled = true; Editor.IsEnabled = TaskCard.IsEnabled = false; Log.Clear();
        Status.Text = preview ? "Local inspection" : "Running · " + (hotkey ? "Ctrl + Alt + F8 to stop" : "Use Stop to cancel");
        using var registration = cts.Token.Register(() => pending?.TrySetCanceled());
        try
        {
            var approved = new[] { target }.Concat(Extra.SelectedItems.Cast<WindowRef>()).Distinct().ToArray();
            if (approved.Length > 5) { Report("Choose at most five windows."); return; }
            var windows = new List<(string, IDesktop)>();
            PinSelection();
            foreach (var w in approved)
            {
                var selected = await selections[w].WaitAsync(cts.Token);
                selected.Check(await Task.Run(()=>Scope.Read(w),cts.Token));
                windows.Add((w.Title,new Desktop(w,Vision.IsChecked == true,(proposals,image)=>Confirm(w,proposals,image)).Bind(selected)));
            }
            var desktop = new Workspace(windows.ToArray(), Report, Render);
            if (preview)
            {
                var view = await desktop.Inspect(cts.Token);

                Report($"Found {view.Controls.Length} controls. No network request.");
            }
            else
            {
                var job = new Job(Goal.Text, Include.IsChecked == true ? Facts.Text : "", (int)Budget.SelectedItem, Auto.IsChecked == true, Expected.Text.Trim());
                IPlanner planner = mode switch
                {
                    0 => new Gemini(Http, Secret.Password.Trim(), Model.Text.Trim()),
                    1 => new OpenAiComputer(Http, OpenSecret.Password.Trim(), OpenModel.Text.Trim()),
                    _ => new LocalForm()
                };
                Report(await Agent.Run(job, desktop, planner, Report, cts.Token, Checkpoint));
            }
        }
        catch (OperationCanceledException) { Report("Run stopped or timed out."); }
        catch (TargetChanged ex)
        {
            Refresh(this,new()); Targets.SelectedIndex=-1; Extra.UnselectAll();
            Tree.Clear(); ClickPreview.Source=null; ScreenTitle.Text="Selection expired"; Indicator.Text="";
            Report(ex.Message);
        }
        catch (System.Windows.Automation.ElementNotAvailableException) { Report("The selected control disappeared. Inspect the page again."); }
        catch (Exception ex) { Report(ex is StaleView or InvalidOperationException or InvalidDataException or ArgumentException ? ex.Message : "Desktop operation interrupted. Check the selected window and inspect again."); }
        finally { running = null; pauseGate = null; Pause.IsEnabled = false; Pause.Content = "Pause"; ReviewButtons(); Stop.IsEnabled = false; Editor.IsEnabled = TaskCard.IsEnabled = true; Status.Text = "Idle · review the result"; }
    }
}
