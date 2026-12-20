namespace DeskPilot;

static class Program
{
    [STAThread]
    public static int Main(string[] args) =>
        args is ["--practice-test"] ? BrowserTrials.Run() : args is ["--smoke-test"] ? Smoke.Run() : new System.Windows.Application().Run(new MainWindow());
}
