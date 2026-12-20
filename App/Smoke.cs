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
        var shell = new MainWindow { ShowActivated = false };
        var field = new TextBox { Margin = new Thickness(16), Height = 42 };
        System.Windows.Automation.AutomationProperties.SetName(field,"Practice input");
        var target = new Window { Title="DeskPilot local test", Width=420, Height=180, Content=field };
        var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        target.ContentRendered += async (_,_) => {
            try {
                var native = new WindowInteropHelper(target).Handle;
                var desktop = new Desktop(new(native,target.Title,(uint)Environment.ProcessId),true,(_,_,_) => Task.FromResult(false));
                var state = await desktop.Inspect(timeout.Token);
                if (state.Image is null || Convert.FromBase64String(state.Image).Length < 200) throw new InvalidOperationException("Missing image");
                var edit = state.Controls.Single(c=>c.Name=="Practice input"&&c.EmptyEditable);
                await desktop.Execute(new Step("set","Smoke fixture",edit.Id,"Pune"),timeout.Token);
                if (field.Text!="Pune") throw new InvalidOperationException("Value not committed");
                var updated = await desktop.Inspect(timeout.Token);
                if (updated.Controls.Any(c=>c.Name=="Practice input"&&c.EmptyEditable)) throw new InvalidOperationException("State not updated");
                app.Shutdown(0);
            } catch(Exception ex) {
                Console.Error.WriteLine(ex);
                app.Shutdown(1);
            }
        };
        shell.Show();
        return app.Run(target);
    }
}
