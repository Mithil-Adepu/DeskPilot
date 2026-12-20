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
    static readonly string FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskPilot", "settings-desktop-preview.dat");
    static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(45) };
    record Saved(string Key, string Model, string Facts, Dictionary<string, string> Tasks, string? OpenKey = null, string? OpenName = null, string Notes = "");
    Dictionary<string, string> tasks = new();
    CancellationTokenSource? running;
    TaskCompletionSource<Decision>? pending;
    TaskCompletionSource<bool>? pauseGate;
    bool hotkey;
    nint handle;
    void TryRegister()
    {
        if (handle == 0 || hotkey) return;
        hotkey = Win.RegisterHotKey(handle, 10, 3, 0x77);
        Shortcut.Text = hotkey ? "Ctrl + Alt + F8 active" : "Shortcut unavailable · use Stop";
        Shortcut.ToolTip = hotkey ? "Cancel remaining work" : "Close other DeskPilot instances and reactivate this window to retry.";
    }
    Window? enlarged;
    void OnZoom(object sender, RoutedEventArgs args)
    {
        if (ClickPreview.Source == null) return;
        var image = new System.Windows.Controls.Image { Source = ClickPreview.Source, Stretch = Stretch.Uniform };
        var popup = new Window
        {
            Owner = this,
            Title = "Observation · Escape to return",
            Content = image,
            Background = Brushes.Black,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = SystemParameters.WorkArea.Width * .88,
            Height = SystemParameters.WorkArea.Height * .85
        };
        popup.KeyDown += (_, key) => { if (key.Key == System.Windows.Input.Key.Escape) popup.Close(); };
        enlarged?.Close();
        enlarged = popup;
        popup.Closed += (_, _) => enlarged = null;
        popup.Show();
    }
    readonly Dictionary<WindowRef, Task<Scope>> selections = new();
    void PinSelection()
    {
        var chosen = Extra.SelectedItems.Cast<WindowRef>().ToHashSet();
        if (Targets.SelectedItem is WindowRef first) chosen.Add(first);
        foreach (var w in selections.Keys.Except(chosen).ToArray()) selections.Remove(w);
        foreach (var w in chosen)
            if (!selections.ContainsKey(w)) selections[w] = Task.Run(() => Scope.Read(w));
    }
    void MemoryChanged(object sender, System.Windows.Controls.TextChangedEventArgs args)
    {
        if (Goal == null || Notes == null || Recall == null || ShareNotes == null) return;
        Recall.Text = Memory.Recall(Goal.Text, Notes.Text);
        ShareNotes.IsChecked = false;
    }
    void StageMode(object sender, RoutedEventArgs args)
    {
        var enabled = Stages.IsChecked == true;
        Expected.Visibility = ExpectedLabel.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        if (!enabled) SaveProgress.IsChecked = false;
        ProgressOptions.Visibility = StageHelp.Visibility = StageExample.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        Auto.IsChecked = false; Auto.IsEnabled = !enabled && Provider.SelectedIndex != 1;
    }
    void UpdateProvider()
    {
        int mode = Provider.SelectedIndex;
        GeminiConfig.Visibility = mode is 0 or 3 ? Visibility.Visible : Visibility.Collapsed;
        OpenConfig.Visibility = mode == 1 ? Visibility.Visible : Visibility.Collapsed;
        MoreWindows.Visibility = mode != 2 ? Visibility.Visible : Visibility.Collapsed;
        Extra.UnselectAll();
        Stages.IsChecked = false; Stages.IsEnabled = mode != 2;
        Auto.IsEnabled = mode != 1; Auto.IsChecked = false;
        ShareNotes.IsEnabled = mode != 2; ShareNotes.IsChecked = false;
        Include.IsEnabled = mode != 2; Include.IsChecked = false;
        Vision.IsEnabled = mode != 2; Vision.IsChecked = false;
        Settings.IsExpanded = mode switch { 0 or 3 => Secret.Password.Length == 0, 1 => OpenSecret.Password.Length == 0, _ => false };
        Privacy.Text = mode switch
        {
            1 => "Paid API · requires window images. OpenAI receives the task, selected titles and screenshots, and stores response state. Use a clean window.",
            2 => "Offline · read visible text, find text X, click NAME, scroll up/down, next tab, previous tab or one label = value per line.",
            3 => "Exact commands and field mappings stay local. Other tasks and sequences ask before sending to Gemini.",
            _ => "Gemini receives your task, selected titles, visible labels and recent actions. Images are optional. Keep sensitive data out of view."
        };
    }
    void OnPause(object sender, RoutedEventArgs args)
    {
        if (pauseGate == null)
        {
            pauseGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Status.Text = pending == null ? "Pause requested · finishes the current operation" : "Paused · review suspended";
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
        Targets.SelectionChanged += (_, _) => { Auto.IsChecked = false; PinSelection(); };
        Extra.SelectionChanged += (_, _) => PinSelection();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width); Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Samples.ItemsSource = new[] { "Examples…", "Read visible text", "Find text deadline", "Scroll down", "Next tab", "Click Help", "Summarize the visible document in three bullets with dates and owners." };
        Samples.SelectedIndex = 0;
        Minutes.ItemsSource = new[] { 10, 30, 60 }; Minutes.SelectedItem = 10;
        Budget.ItemsSource = new[] { 1, 3, 5, 10, 20, 40 }; Budget.SelectedItem = 5;
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(h).AddHook(Hook);
            handle = h; TryRegister();
            if (!hotkey) Status.Text = "Hotkey unavailable. Use the Stop button.";
        };
        Activated += (_, _) => TryRegister();
        Closing += (_, _) => { Cancel(); if (hotkey) Win.UnregisterHotKey(handle, 10); };
        Routines.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,
            new System.Windows.Controls.TextChangedEventHandler((_, _) => SaveGoal.Content = tasks.ContainsKey(Routines.Text.Trim()) ? "Update task" : "Save task"));
        if (!smoke) Loaded += (_, _) => Refresh(this, new());
        try
        {
            if (!smoke && File.Exists(FileName))
            {
                var bytes = ProtectedData.Unprotect(File.ReadAllBytes(FileName), null, DataProtectionScope.CurrentUser);
                var data = JsonSerializer.Deserialize<Saved>(bytes)!;
                OpenSecret.Password = data.OpenKey ?? ""; OpenModel.Text = data.OpenName ?? "gpt-5.4"; Secret.Password = data.Key; Model.Text = data.Model; Facts.Text = data.Facts; tasks = data.Tasks; Notes.Text = data.Notes;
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
    FileWindow? fileWindow;
    string lastResult = "";
    void OpenFiles(object sender, RoutedEventArgs args)
    {
        int mode = Provider.SelectedIndex;
        var dialog = new FileWindow(mode switch { 0 or 3 => "Gemini", 1 => "OpenAI", _ => null },
            (goal, files, token) => FilePlanner.Propose(Http, mode == 1,
                (mode == 1 ? OpenSecret.Password : Secret.Password).Trim(), (mode == 1 ? OpenModel.Text : Model.Text).Trim(),
                goal, files, token), lastResult)
        { Owner = this };
        fileWindow = dialog;
        try { dialog.ShowDialog(); } finally { fileWindow = null; }
    }
    void Cancel() { fileWindow?.StopWork(); enlarged?.Close(); running?.Cancel(); pending?.TrySetResult(new(false)); }
    void OnStop(object sender, RoutedEventArgs args) => Cancel();
    void OnAllow(object sender, RoutedEventArgs args) => pending?.TrySetResult(new(true));
    async void OpenTool(object sender, RoutedEventArgs args)
    {
        if (running != null || sender is not System.Windows.Controls.Button { Tag: string name }) return;
        string? path = name switch
        {
            "notepad.exe" or "calc.exe" or "mspaint.exe" => Path.Combine(Environment.SystemDirectory, name),
            "explorer.exe" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), name),
            _ => null
        };
        if (path == null || !File.Exists(path)) { Report("App unavailable. Open it manually and refresh."); return; }
        try
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = false });
            await Task.Delay(850);
            if (running != null || !IsLoaded) return;
            Targets.SelectedIndex = -1;
            Refresh(this, new());
            Report("Select the new window. If it is still opening, refresh again.");
        }
        catch (System.ComponentModel.Win32Exception) { Report("Windows could not start that app. Open it manually and refresh."); }
    }
    void Refresh(object sender, RoutedEventArgs args)
    {
        var prior = Targets.SelectedItem;
        selections.Clear();
        Targets.ItemsSource = Win.Windows(); Extra.ItemsSource = Targets.ItemsSource;
        Targets.SelectedItem = prior; PinSelection(); Auto.IsChecked = false;
    }
    void LoadSample(object sender, System.Windows.Controls.SelectionChangedEventArgs args)
    {
        if (Samples.SelectedIndex <= 0) return;
        var sample = (string)Samples.SelectedItem;
        Samples.SelectedIndex = 0;
        if (Goal.Text.Length > 0 && MessageBox.Show(this, "Replace task text?", "Example", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        Goal.Text = sample; Stages.IsChecked = false; Expected.Clear(); Auto.IsChecked = false;
        Report("Example loaded. Choose Offline for exact commands or Auto for local-first routing.");
    }
    void ToggleResult(object sender, RoutedEventArgs args)
    {
        var show = ResultText.Visibility != Visibility.Visible;
        ResultText.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        Log.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        ResultButton.Content = show ? "Activity" : "Show result";
    }
    void ResetResult()
    {
        if (ResultText.Visibility == Visibility.Visible) ToggleResult(this, new());
        ResultText.Clear(); ResultButton.Visibility = Visibility.Collapsed; RunSummary.Text = "Activity";
        lastResult = "";
    }
    void Report(string text)
    {
        Log.AppendText(text + Environment.NewLine); Log.ScrollToEnd();
    }
    void SaveSettings(object sender, RoutedEventArgs args)
    {
        try
        {
            var data = new Saved(Secret.Password.Trim(), Model.Text.Trim(), Facts.Text, tasks, OpenSecret.Password.Trim(), OpenModel.Text.Trim(), Notes.Text);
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
        var updated = tasks.ContainsKey(name); tasks[name] = Goal.Text; SaveGoal.Content = "Update task";
        Routines.ItemsSource = tasks.Keys.ToArray();
        Routines.SelectedItem = name; Report(updated ? "Task updated in memory." : "Task added in memory.");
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
    static readonly string ProgressFile = Path.Combine(Path.GetDirectoryName(FileName)!, "workflow-v1.dat");
    static void SaveRemaining(string text)
    {
        var tmp = ProgressFile + ".tmp";
        if (text.Length == 0) { File.Delete(tmp); File.Delete(ProgressFile); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(ProgressFile)!);
        var bytes = ProtectedData.Protect(System.Text.Encoding.UTF8.GetBytes(text), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(tmp, bytes);
        File.Move(tmp, ProgressFile, true);
    }
    void RestoreProgress(object sender, RoutedEventArgs args)
    {
        if (Provider.SelectedIndex == 2) { Report("Choose a cloud provider or Auto for sequences first."); return; }
        try
        {
            var text = System.Text.Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(ProgressFile), null, DataProtectionScope.CurrentUser));
            Workflow.Parse(text);
            if (text.Length > Goal.MaxLength) throw new InvalidDataException();
            if (MessageBox.Show(this, "Replace the current task with unfinished stages? Check for partial actions before running again. Corrections are not saved.", "Load checkpoint", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            Stages.IsChecked = true; Goal.Text = text; Expected.Clear(); SaveProgress.IsChecked = true;
            Include.IsChecked = ShareNotes.IsChecked = Vision.IsChecked = Auto.IsChecked = false;
            Refresh(this, new()); Targets.SelectedIndex = -1; Extra.UnselectAll();
            Report("Review the first unfinished stage, select windows again and inspect before running.");
        }
        catch (FileNotFoundException) { Report("No saved stages."); }
        catch { Report("No readable checkpoint for this Windows user."); }
    }
    void DiscardProgress(object sender, RoutedEventArgs args)
    {
        if (MessageBox.Show(this, "Delete saved stages?", "Discard checkpoint", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        try { SaveRemaining(""); SaveProgress.IsChecked = false; Report("Checkpoint cleared."); }
        catch { Report("Could not remove checkpoint."); }
    }
    void Forget(object sender, RoutedEventArgs args)
    {
        if (MessageBox.Show("Erase checkpoints, tasks, context, notes and keys?", "DeskPilot", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        try { SaveRemaining(""); File.Delete(FileName); File.Delete(FileName + ".tmp"); } catch { Report("Could not remove saved data."); return; }
        enlarged?.Close(); OpenSecret.Clear(); Secret.Clear(); Tree.Clear(); ClickPreview.Source = null; ResetResult(); Notes.Clear(); Facts.Clear(); tasks.Clear(); Routines.ItemsSource = null; Routines.Text = ""; Goal.Clear(); Expected.Clear(); Log.Clear(); ScreenTitle.Text = "Observation"; Indicator.Text = "";
    }
    void Render(View view)
    {
        enlarged?.Close();
        ScreenTitle.Text = $"Active {view.ActiveId} · {view.Window}";
        Indicator.Text = $"{view.Controls.Length} controls" + (view.Truncated ? " · partial view" : "");
        Tree.Text = string.Join("\n", view.Controls.Select(c => $"{c.Id,3}   {c.Role,-12}  {c.Name} {(c.State is null ? "" : " · " + c.State)}"));
        Zoom.Visibility = view.Image == null ? Visibility.Collapsed : Visibility.Visible;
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
        Rescan.IsEnabled = !corrected && pauseGate == null;
        Revise.IsEnabled = corrected && pauseGate == null;
    }
    void EditCorrection(object sender, System.Windows.Controls.TextChangedEventArgs args)
    {
        if (IsLoaded) ReviewButtons();
    }
    void OnRescan(object sender, RoutedEventArgs args) => pending?.TrySetResult(new(false, Rescan: true));
    void OnRevise(object sender, RoutedEventArgs args) => pending?.TrySetResult(new(false, Correction.Text));
    async Task<Decision> Confirm(WindowRef current, Proposal[] proposals, string? image)
    {
        if (running?.IsCancellationRequested != false) return new(false);
        running.Token.ThrowIfCancellationRequested(); pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var s = proposals[0].Step;
        ApprovalTitle.Text = proposals.Length == 1 ? "Review the next action" : $"Review {proposals.Length} actions together";
        Allow.Content = proposals.Length == 1 ? "Allow once" : $"Allow all {proposals.Length}";
        Details.Text = current + "\n" + string.Join("\n", proposals.Select((p, i) =>
            $"{i + 1}. {p.Step.Action} · {p.Target?.Name} {p.Step.Text}" +
            (p.Step.X >= 0 ? $" ({p.Step.X}, {p.Step.Y})" : "") + " · " + p.Step.Reason));
        Details.ScrollToHome();
        Rescan.Visibility = localRun ? Visibility.Collapsed : Visibility.Visible;
        Steer.Visibility = localRun ? Visibility.Collapsed : Visibility.Visible;
        Correction.Clear();
        ReviewButtons();
        if (s.X >= 0 && image != null) PreviewPoint(image, s.X, s.Y, s.Path);
        Approval.Visibility = Visibility.Visible; Activate();
        try
        {
            var token = running.Token;
            var selected = await selections[current].WaitAsync(token);
            while (!pending.Task.IsCompleted)
            {
                var tick = Task.Delay(850, token);
                if (await Task.WhenAny(pending.Task, tick) == pending.Task) break;
                token.ThrowIfCancellationRequested();
                selected.Check(await Task.Run(() => Scope.Read(current), token));
            }
            return await pending.Task;
        }
        finally { enlarged?.Close(); Approval.Visibility = Visibility.Collapsed; Details.Clear(); Correction.Clear(); pending = null; }
    }
    bool navigationUsed, localRun;
    void Preview(object sender, RoutedEventArgs args) => Start(true);
    void Run(object sender, RoutedEventArgs args) => Start(false);
    async void Start(bool preview)
    {
        if (running != null) return;
        Log.Clear(); ResetResult();
        if (Targets.SelectedItem is not WindowRef target) { Report("Choose an open, non-minimized window."); return; }
        int mode = Provider.SelectedIndex;
        var route = Routing.Choose(mode, Goal.Text, Stages.IsChecked == true);
        localRun = route is Route.Forms or Route.Command;
        if (mode == 3 && !preview && !localRun && MessageBox.Show(this, "This task needs Gemini. Share your task, selected window titles, visible controls and enabled images or context? API charges may apply.", "Confirm cloud routing", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        if (mode == 3) mode = localRun ? 2 : 0;
        if (!preview && mode != 2 && string.IsNullOrWhiteSpace(mode == 0 ? Secret.Password : OpenSecret.Password)) { Settings.IsExpanded = true; Report("Enter the selected provider’s key first."); return; }
        if (!preview && mode == 1)
        {
            if (Vision.IsChecked != true) { Report("Check Send window images to use OpenAI."); return; }
            if (MessageBox.Show(this, "This run sends screenshots to the paid OpenAI API and uses server-side response history. Continue?", "OpenAI computer use", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        }
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(!preview && Stages.IsChecked == true ? (int)Minutes.SelectedItem : 10));
        running = cts; Pause.IsEnabled = !preview; Stop.IsEnabled = true; Editor.IsEnabled = TaskCard.IsEnabled = false; Log.Clear();
        Status.Text = preview ? "Local inspection" : mode switch { 0 => "Running · Gemini", 1 => "Running · OpenAI", _ => "Running · offline" };
        Report($"{DateTime.Now:T} · {Status.Text}");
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
                selected.Check(await Task.Run(() => Scope.Read(w), cts.Token));
                windows.Add((w.Title, new Desktop(w, Vision.IsChecked == true, (proposals, image) => Confirm(w, proposals, image))
                { Metric = Timings.IsChecked == true ? line => Dispatcher.InvokeAsync(() => Report(line)) : null }.Bind(selected)));
            }
            async Task<(string Title, IDesktop Desktop)> Renew(int index, CancellationToken token)
            {
                var prior = approved[index];
                var old = await selections[prior].WaitAsync(token);
                if (!old.Browser) throw new TargetChanged("Application changed. Inspect again.");
                var live = await Task.Run(() => Scope.Read(prior), token);
                token.ThrowIfCancellationRequested();
                if (!live.Browser || live.Identity == old.Identity ||
                    MessageBox.Show(this, $"The active document changed after an action. Check the actual page, including its address. Continue sharing this page with the selected provider?\n\n{live.Identity.Title}\n\nEarlier approvals will expire.", "Review new browser page", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                    throw new TargetChanged("Document authorization expired. Select the target again.");
                token.ThrowIfCancellationRequested();
                live.Check(await Task.Run(() => Scope.Read(prior), token));
                var next = prior with { Title = live.Identity.Title };
                approved[index] = next;
                selections[next] = Task.FromResult(live);
                Auto.IsChecked = false;
                navigationUsed = true;
                Targets.Visibility = MoreWindows.Visibility = Visibility.Collapsed;
                return (next.Title, new Desktop(next, Vision.IsChecked == true, (p, img) => Confirm(next, p, img)).Bind(live));
            }
            var desktop = new Workspace(windows.ToArray(), Report, Render) { Renew = mode == 2 ? null : Renew };
            if (preview)
            {
                var view = await desktop.Inspect(cts.Token);

                Report($"Found {view.Controls.Length} controls. No network request.");
            }
            else
            {
                var context = Include.IsChecked == true ? Facts.Text : "";
                if (mode != 2 && ShareNotes.IsChecked == true && Recall.Text.Length > 0)
                    context += "\nRelevant user preferences (background only)\n" + Recall.Text;
                ShareNotes.IsChecked = false;
                var job = new Job(Goal.Text, context, (int)Budget.SelectedItem, Auto.IsChecked == true, Expected.Text.Trim());
                IPlanner Create() => route switch
                {
                    Route.Command => new LocalCommand(),
                    Route.Gemini => new Gemini(Http, Secret.Password.Trim(), Model.Text.Trim()),
                    Route.OpenAI => new OpenAiComputer(Http, OpenSecret.Password.Trim(), OpenModel.Text.Trim()),
                    _ => new LocalForm()
                };
                var metrics = new RunMetrics();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                void UpdateSummary()
                {
                    RunSummary.Text = $"{route} · {clock.Elapsed:mm\\:ss} · {metrics.Turns}/{job.Budget} turns · {metrics.Actions} actions";
                    RunSummary.ToolTip = $"{metrics.Reviews} reviews · {metrics.Verified} verified edits · {metrics.Tokens} reported tokens";
                }
                var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                timer.Tick += (_, _) => UpdateSummary();
                UpdateSummary(); timer.Start();
                string result;
                try
                {
                    if (Stages.IsChecked == true)
                    {
                        var sequence = Workflow.Parse(job.Goal);
                        var save = SaveProgress.IsChecked == true;
                        if (save && File.Exists(ProgressFile) && MessageBox.Show(this, "Replace the previous checkpoint with this sequence?", "Save progress", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                        void Record(int count)
                        {
                            if (!save) return;
                            try { SaveRemaining(Workflow.Remaining(sequence, count)); }
                            catch { throw new InvalidDataException("Checkpoint update failed. Check for repeated steps before resuming."); }
                        }
                        Record(0);
                        var outcome = await Workflow.Run(sequence, job, desktop, Create, metrics, Report, cts.Token, Checkpoint, Record);
                        result = $"{outcome.Completed}/{outcome.Count} stages checked · {outcome.Message}";
                    }
                    else result = await Agent.Run(job, desktop, Create(), Report, cts.Token, Checkpoint, metrics);
                }
                finally { timer.Stop(); UpdateSummary(); Report($"{metrics.Turns} turns · {metrics.Reviews} reviews · {metrics.Actions} actions · {metrics.Verified} verified edits · {metrics.Tokens} tokens"); }
                Report(result);
                ResultText.Text = result;
                ResultButton.Visibility = Visibility.Visible;
                string prefix = route == Route.Command ? "Local result · " : "Model result · ";
                lastResult = result.StartsWith(prefix, StringComparison.Ordinal) ? result[prefix.Length..] : "";
            }
        }
        catch (OperationCanceledException) { Report("Run stopped or timed out."); }
        catch (Unconfirmed ex)
        {
            Auto.IsChecked = false;
            Report(ex.Message);
        }
        catch (TargetChanged ex)
        {
            Refresh(this, new()); Targets.SelectedIndex = -1; Extra.UnselectAll();
            Tree.Clear(); ClickPreview.Source = null; ScreenTitle.Text = "Selection expired"; Indicator.Text = "";
            Report(ex.Message);
        }
        catch (System.Windows.Automation.ElementNotAvailableException) { Report("The selected control disappeared. Inspect the page again."); }
        catch (Exception ex) { Report(ex is StaleView or InvalidOperationException or InvalidDataException or ArgumentException ? ex.Message : "Desktop operation interrupted. Check the selected window and inspect again."); }
        finally
        {
            if (navigationUsed)
            {
                navigationUsed = false;
                Targets.Visibility = Visibility.Visible;
                MoreWindows.Visibility = Provider.SelectedIndex == 2 ? Visibility.Collapsed : Visibility.Visible;
                Refresh(this, new()); Targets.SelectedIndex = -1; Extra.UnselectAll();
            }
            running = null; pauseGate = null; Pause.IsEnabled = false; Pause.Content = "Pause"; ReviewButtons(); Stop.IsEnabled = false; Editor.IsEnabled = TaskCard.IsEnabled = true; Status.Text = "Idle · review the result";
        }
    }
}
