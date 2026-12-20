using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace DeskPilot;

// Opt-in, interactive, local-only fixture. Never attach to an existing user profile.
internal static class BrowserTrials
{
    static string? Locate(string relative) => new[]{
        Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.LocalApplicationData
    }.Select(root => Path.Combine(Environment.GetFolderPath(root), relative)).FirstOrDefault(File.Exists);

    internal static int Run()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var shell = new Window
        {
            Title = "DeskPilot · isolated offline browser trials",
            Width = 550,
            Height = 180,
            Content = new System.Windows.Controls.TextBlock { Text = "Testing fictional data in temporary profiles. Leave mouse and keyboard idle. Close this window to stop.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18) }
        };
        using var stop = new CancellationTokenSource();
        shell.Closing += (_, _) => stop.Cancel();
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskPilot", "Trials", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        shell.ContentRendered += async (_, _) =>
        {
            int passed = 0;
            var samples = new List<Trial>();
            foreach (var (browser, relative) in new[]{
                ("Chrome",@"Google\Chrome\Application\chrome.exe"),
                ("Brave",@"BraveSoftware\Brave-Browser\Application\brave.exe"),
                ("Edge",@"Microsoft\Edge\Application\msedge.exe")})
                foreach (var auto in new[] { false, true })
                    for (int trial = 1; trial <= 3; trial++)
                    {
                        if (stop.IsCancellationRequested) { app.Shutdown(2); return; }
                        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                        deadline.CancelAfter(TimeSpan.FromSeconds(40));
                        var token = deadline.Token;
                        var timer = Stopwatch.StartNew();
                        string result = "Blocked · browser missing";
                        int approvals = 0;
                        var timings = new System.Collections.Concurrent.ConcurrentQueue<string>();
                        if (Locate(relative) is string path)
                        {
                            var id = Guid.NewGuid().ToString("N");
                            var title = "DeskPilot practice " + id;
                            var page = Path.Combine(folder, id + ".html");
                            var profile = Path.Combine(folder, browser + id);
                            WindowRef? window = null;
                            try
                            {
                                string html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Practice.html"));
                                File.WriteAllText(page, html.Replace("<title>DeskPilot practice</title>", "<title>" + title + "</title>"));
                                var start = new ProcessStartInfo(path) { UseShellExecute = false };
                                foreach (var flag in new[] { "--user-data-dir=" + profile, "--no-first-run", "--no-default-browser-check", "--force-renderer-accessibility", "--app=" + new Uri(page).AbsoluteUri })
                                    start.ArgumentList.Add(flag);
                                using var process = Process.Start(start) ?? throw new InvalidOperationException();
                                while (window == null)
                                {
                                    await Task.Delay(200, token);
                                    window = Win.Windows().SingleOrDefault(w => w.Title.StartsWith(title, StringComparison.Ordinal) && w.Process == process.Id);
                                }
                                var desktop = new Desktop(window, false, (group, _) =>
                                {
                                    approvals++;
                                    return Task.FromResult(new Decision(group.Length == 2 && group.All(p => p.Step.Action == "set")));
                                })
                                { Metric = timings.Enqueue };
                                await desktop.Inspect(token);
                                var goal = new Job("First name = Mithil\nCity = Bangalore", "", 5, auto);
                                var form = new LocalForm();
                                var outcome = await Agent.Run(goal, desktop, form, line =>
                                {
                                    if (line.StartsWith("Verified field") || line.StartsWith("Attempt ")) timings.Enqueue(line);
                                }, token);
                                var state = await desktop.Inspect(token);
                                bool fields = state.Controls.Any(c => c.Name.Trim() == "First name" && c.LocalValue == "Mithil")
                                    && state.Controls.Any(c => c.Name.Trim() == "City" && c.LocalValue == "Bangalore");
                                if (!fields || !outcome.Contains("Filled 2 fields locally") || approvals != (auto ? 0 : 1))
                                    result = "Failed · fields, approvals or accounting";
                                else
                                {
                                    var button = state.Controls.Single(c => c.Name == "Preview" && c.Role == "Button");
                                    await desktop.Execute(new Step("click", "Local preview", button.Id), token);
                                    result = "Failed · preview unconfirmed";
                                    for (int i = 0; i < 6; i++)
                                    {
                                        await Task.Delay(150, token);
                                        if ((await desktop.Inspect(token)).Controls.Any(c => c.Name.Contains("Preview for Mithil in Bangalore")))
                                        { result = "Pass"; passed++; break; }
                                    }
                                }
                            }
                            catch (Exception e) { result = "Incomplete · " + e.GetType().Name; }
                            finally
                            {
                                // Close only the unique test window if the fixture is still active.
                                if (window != null && Win.Windows().Contains(window)) CloseFixture(window.Handle, 0x10, 0, 0);
                            }
                        }
                        var elapsedMs = timer.ElapsedMilliseconds;
                        samples.Add(new(browser, auto, trial, result, elapsedMs, approvals));
                        File.AppendAllText(Path.Combine(folder, "results.jsonl"), JsonSerializer.Serialize(new
                        {
                            build = typeof(BrowserTrials).Assembly.GetName().Version?.ToString(),
                            browser,
                            auto,
                            trial,
                            result,
                            approvals,
                            timings,
                            elapsedMs
                        }) + Environment.NewLine);
                        File.WriteAllText(Path.Combine(folder, "summary.txt"), TrialReport.Summarize(samples));
                        await Task.Delay(750);
                    }
            if (!stop.IsCancellationRequested) MessageBox.Show($"{passed}/18 verified. Results and isolated profiles are in {folder}");
            app.Shutdown(passed == 18 ? 0 : 1);
        };
        return app.Run(shell);
    }
    [System.Runtime.InteropServices.DllImport("user32", EntryPoint = "PostMessageW")]
    static extern bool CloseFixture(nint hwnd, uint message, nint w, nint l);
}
