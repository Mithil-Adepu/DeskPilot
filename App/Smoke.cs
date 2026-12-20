using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace DeskPilot;

// Two live WPF windows, no credentials, browser or provider calls. Run on an interactive Windows desktop.
internal static class Smoke
{
    public static int Run()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var shell = new MainWindow(true) { ShowActivated = false };
        var field = new TextBox { Margin = new Thickness(16), Height = 42 };
        System.Windows.Automation.AutomationProperties.SetName(field, "Practice input");
        var target = new Window { Title = "DeskPilot local test", Width = 420, Height = 180, Content = field };
        var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(38));
        // Replacing Content for the second fixture raises ContentRendered again.
        bool started = false;
        target.ContentRendered += async (_, _) =>
        {
            if (started) return;
            started = true;
            try
            {
                target.Activate();
                await target.Dispatcher.InvokeAsync(() => target.UpdateLayout(), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                var native = new WindowInteropHelper(target).Handle;
                for (int i = 0; i < 20 && Win.GetForegroundWindow() != native; i++) await Task.Delay(50, timeout.Token);
                if (Win.GetForegroundWindow() != native) throw new InvalidOperationException("Fixture never gained foreground focus.");
                var desktop = new Desktop(new(native, target.Title, (uint)Environment.ProcessId), true, (_, _) => Task.FromResult(new Decision(false)));
                var state = await desktop.Inspect(timeout.Token);
                if (state.Image is null || Convert.FromBase64String(state.Image).Length < 200) throw new InvalidOperationException("Missing image");
                var edit = state.Controls.SingleOrDefault(c => c.Name == "Practice input" && c.EmptyEditable)
                    ?? throw new InvalidOperationException("Expected writable Practice input. Observed " +
                        string.Join(", ", state.Controls.Select(c => $"{c.Id} {c.Role} {c.Name} {c.State}")));
                await desktop.Execute(new Step("set", "Smoke fixture", edit.Id, "Pune"), timeout.Token);
                if (field.Text != "Pune") throw new InvalidOperationException("Value not committed");
                var updated = await desktop.Inspect(timeout.Token);
                if (updated.Controls.Any(c => c.Name == "Practice input" && c.EmptyEditable)) throw new InvalidOperationException("State not updated");
                if (updated.Width < 1 || updated.Height < 1) throw new InvalidOperationException("Bad screenshot dimensions");
                await desktop.Execute(new Step("click", "Click fixture", edit.Id), timeout.Token);
                await Task.Delay(250);
                if (!field.IsKeyboardFocused) throw new InvalidOperationException("Click failed");
                await desktop.Inspect(timeout.Token);
                await desktop.Execute(new Step("key", "Select text", Text: "SelectAll"), timeout.Token);
                await Task.Delay(200);
                await desktop.Inspect(timeout.Token);
                await desktop.Execute(new Step("type", "Enter sample text", Text: "Mira 42"), timeout.Token);
                await Task.Delay(250);
                if (field.Text != "Mira 42") throw new InvalidOperationException("Keyboard readback failed");
                field.Clear();
                await Task.Delay(160);
                var offlineResult = await Agent.Run(new Job("Practice input = Offline", "", 3, true), desktop, new LocalForm(), _ => { }, timeout.Token);
                if (field.Text != "Offline" || !offlineResult.Contains("Filled 1 field locally")) throw new InvalidOperationException("Offline loop failed: " + offlineResult);
                var handler = new SmokeComputer();
                using var client = new System.Net.Http.HttpClient(handler);
                var planner = new OpenAiComputer(client, "fixture", "gpt-5.4");
                var expected = new Queue<string>(["point", "key,type"]);
                var fixture = new Desktop(new(native, target.Title, (uint)Environment.ProcessId), true,
                    (group, image) => Task.FromResult(new Decision(image != null && expected.Dequeue() == string.Join(",", group.Select(p => p.Step.Action)))));
                var workspace = new Workspace([(target.Title, fixture)], _ => { });
                var result = await Agent.Run(new Job("Replace the sample", "", 3, false), workspace, planner, _ => { }, timeout.Token);
                if (field.Text != "Computer 83" || handler.Requests != 2 || expected.Count != 0 || !result.Contains("Computer 83 visible"))
                    throw new InvalidOperationException("Computer loop failed: " + result);
                var first = new TextBox();
                var city = new TextBox();
                System.Windows.Automation.AutomationProperties.SetName(first, "First name");
                System.Windows.Automation.AutomationProperties.SetName(city, "City");
                target.Content = new StackPanel { Children = { first, city } };
                await Task.Delay(180, timeout.Token);
                foreach (var auto in new[] { false, true })
                    for (int trial = 0; trial < 3; trial++)
                    {
                        first.Clear(); city.Clear();
                        await Task.Delay(100, timeout.Token);
                        int reviews = 0;
                        var pair = new Desktop(new(native, target.Title, (uint)Environment.ProcessId), false, (group, _) =>
                        {
                            reviews++;
                            return Task.FromResult(new Decision(group.Length == 2));
                        });
                        var actual = await Agent.Run(new Job("First name = Mithil\nCity = Bangalore", "", 5, auto), pair, new LocalForm(), _ => { }, timeout.Token);
                        if (first.Text != "Mithil" || city.Text != "Bangalore" || !actual.Contains("Filled 2 fields locally") || reviews != (auto ? 0 : 1))
                            throw new InvalidOperationException("WPF pair trial failed.");
                    }
                app.Shutdown(0);
            }
            catch (Exception ex)
            {
                System.IO.File.WriteAllText("smoke-failure.txt", ex.ToString());
                app.Shutdown(1);
            }
        };
        // Render the blank test instance only. It never reads user settings or enumerates live titles.
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
        {
            shell.ContentRendered += (_, _) =>
            {
                var canvas = new System.Windows.Media.Imaging.RenderTargetBitmap((int)shell.ActualWidth, (int)shell.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                canvas.Render(shell);
                var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(canvas));
                using var file = System.IO.File.Create("deskpilot-preview.png");
                enc.Save(file);
            };
        }
        shell.Show();
        return app.Run(target);
    }
}
