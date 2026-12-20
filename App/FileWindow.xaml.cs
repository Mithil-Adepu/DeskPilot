using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace DeskPilot;

public partial class FileWindow : Window
{
    readonly Func<string, IReadOnlyList<SelectedFile>, CancellationToken, Task<FileAction[]>> propose;
    readonly string? provider;
    string[] paths = [];
    FileWorkspace? workspace;
    FileAction[] actions = [];
    readonly Stack<FileWorkspace> batches = new();
    CancellationTokenSource? busy;
    string Kind => (string)((ComboBoxItem)Mode.SelectedItem).Tag;

    public FileWindow(string? name, Func<string, IReadOnlyList<SelectedFile>, CancellationToken, Task<FileAction[]>> planner, string last)
    {
        InitializeComponent();
        provider = name;
        propose = planner;
        Cloud.IsEnabled = name != null;
        Cloud.Content = name == null ? "AI · choose a provider in DeskPilot" : "Ask " + name + " to plan";
        Mode.SelectionChanged += (_, _) => Configure();
        Argument.TextChanged += (_, _) => Invalidate();
        Body.TextChanged += (_, _) => Invalidate();
        Read.Checked += (_, _) => Invalidate();
        Read.Unchecked += (_, _) => Invalidate();
        Body.Text = last;
        Mode.SelectedIndex = last.Length > 0 ? 5 : 0;
        Closing += (_, e) =>
        {
            if (busy != null) { StopWork(); e.Cancel = true; }
            else if (batches.Count > 0 && !Confirm("Closing clears this session's undo history. Keep the changes and close?")) e.Cancel = true;
        };
    }
    bool Confirm(string question) => MessageBox.Show(this, question, Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    void Configure()
    {
        Invalidate();
        Read.IsChecked = false;
        Read.Visibility = Kind == "ai" ? Visibility.Visible : Visibility.Collapsed;
        Pick.Visibility = Sources.Visibility = Kind == "draft" ? Visibility.Collapsed : Visibility.Visible;
        Argument.Visibility = Label.Visibility = Kind is "prefix" or "combine" or "draft" or "ai" ? Visibility.Visible : Visibility.Collapsed;
        Body.Visibility = Kind == "draft" ? Visibility.Visible : Visibility.Collapsed;
        Label.Text = Kind switch { "prefix" => "Prefix", "ai" => "What should I do?", "draft" => "Filename and document text", _ => "New filename" };
        Argument.Text = Kind switch { "draft" => "Draft.md", "combine" => "Combined.md", _ => "" };
        Hint.Text = Kind switch
        {
            "ai" => "One provider request with your instruction, filenames and sizes. Document text is optional. No window captures or saved context.",
            "sort" => "Offline · move into subfolders such as PDF or JPG in the destination.",
            "prefix" => "Offline · rename by moving to the destination. Choose the original folder to rename in place.",
            "combine" => "Offline · join UTF-8 text and Markdown in selection order, up to 32,000 bytes total.",
            "draft" => "Offline · edit the last task result or write a new .txt or .md file.",
            _ => "Offline · up to 40 documents, images or media files. 128 MiB each."
        };
    }
    void Invalidate()
    {
        workspace = null; actions = []; Apply.IsEnabled = false; Review.Clear();
        Status.Text = "Preview the current selection before making changes.";
    }
    void OnFiles(object sender, RoutedEventArgs args)
    {
        var dialog = new OpenFileDialog { Multiselect = true, Filter = "Documents and media|*.txt;*.md;*.csv;*.json;*.pdf;*.docx;*.xlsx;*.pptx;*.jpg;*.jpeg;*.png;*.webp;*.gif;*.mp3;*.mp4;*.wav" };
        if (dialog.ShowDialog(this) != true) return;
        Invalidate(); paths = dialog.FileNames;
        Sources.Text = string.Join("\n", paths);
        if (Destination.Text.Length == 0) Destination.Text = Path.GetDirectoryName(paths[0])!;
    }
    void OnFolder(object sender, RoutedEventArgs args)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(this) != true) return;
        Invalidate(); Destination.Text = dialog.FolderName;
    }
    public void StopWork() => busy?.Cancel();
    void OnStop(object sender, RoutedEventArgs args) => StopWork();
    async Task Work(Func<CancellationToken, Task> run)
    {
        if (busy != null) return;
        using var cts = new CancellationTokenSource();
        busy = cts;
        Plan.IsEnabled = Apply.IsEnabled = Editor.IsEnabled = Undo.IsEnabled = false; Stop.IsEnabled = true;
        try { await run(cts.Token); }
        catch (OperationCanceledException) { Status.Text = cts.IsCancellationRequested ? "Stopped. Review any changes below." : "Provider timed out."; }
        catch (InvalidDataException ex) { Status.Text = ex.Message; }
        catch (Exception) { Status.Text = "Could not complete the operation. Check the connection, local permissions and file availability."; }
        finally
        {
            Stop.IsEnabled = false; busy = null;
            Editor.IsEnabled = Plan.IsEnabled = true;
            Apply.IsEnabled = workspace != null && actions.Length > 0;
            Undo.IsEnabled = batches.Count > 0;
        }
    }
    async void OnPlan(object sender, RoutedEventArgs args)
    {
        Invalidate();
        var op = Kind;
        string folder = Destination.Text, input = Argument.Text.Trim(), body = Body.Text;
        bool read = op == "combine" || op == "ai" && Read.IsChecked == true;
        if (folder.Length == 0) { Status.Text = "Choose a destination folder."; return; }
        if (op == "ai" && !Confirm($"Send your instruction, selected filenames and sizes{(read ? " and full selected text documents" : "")} to {provider}? API charges may apply.")) return;
        await Work(async token =>
        {
            Status.Text = "Checking selected files…";
            var scope = await Task.Run(() => new FileWorkspace(folder, op == "draft" ? [] : paths, read, token), token);
            token.ThrowIfCancellationRequested();
            var plan = op == "ai" ? await propose(input, scope.Files, token) : FilePlanner.Local(scope.Files, op, input, body);
            Review.Text = await Task.Run(() => scope.Preview(plan, token), token);
            token.ThrowIfCancellationRequested();
            Review.ScrollToHome(); workspace = scope; actions = plan;
            Status.Text = $"{plan.Length} operations · {plan.Count(a => a.Kind == "move")} moves · {plan.Count(a => a.Kind == "copy")} copies · {plan.Count(a => a.Kind == "write")} drafts. No changes made.";
        });
    }
    void Receipts(FileWorkspace scope)
    {
        Review.Text = string.Join("\n", scope.Changes.Select(r => (r.Created ? "Created" : "Moved from " + r.From) + " → " + r.To));
    }
    async void OnApply(object sender, RoutedEventArgs args)
    {
        if (workspace is not { } scope) return;
        var plan = actions;
        if (!Confirm($"Apply {plan.Length} reviewed operations, including {plan.Count(a => a.Kind == "move")} moves or renames?")) return;
        Invalidate();
        await Work(async token =>
        {
            Status.Text = "Checking and applying…";
            try
            {
                await Task.Run(() => scope.Apply(plan, token), token);
                Status.Text = $"{scope.Changes.Count} file operations verified.";
            }
            finally
            {
                if (scope.Changes.Count > 0) batches.Push(scope);
                Receipts(scope);
            }
        });
    }
    async void OnUndo(object sender, RoutedEventArgs args)
    {
        if (!batches.TryPeek(out var scope) || !Confirm($"Reverse {scope.Changes.Count} changes? New outputs will move to DeskPilot Recovery.")) return;
        Invalidate();
        await Work(async token =>
        {
            try
            {
                await Task.Run(() => scope.Undo(token), token);
                Status.Text = "Batch reversed.";
            }
            finally
            {
                if (scope.Changes.Count == 0) batches.Pop();
                else Receipts(scope);
            }
        });
    }
}
