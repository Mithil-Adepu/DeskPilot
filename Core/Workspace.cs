namespace DeskPilot;

// Only the windows explicitly selected for this run can be addressed by the planner.
public sealed class Workspace((string Title, IDesktop Desktop)[] selected, Action<string> report, Action<View>? observed = null) : IDesktop
{
    int current;
    IDesktop Active => selected[current].Desktop;
    public async Task<View> Inspect(CancellationToken token)
    {
        var view = await Active.Inspect(token);
        var windows = selected.Select((entry, index) => new WindowOption(index + 1, entry.Title)).ToArray();
        var state = view with { Windows = windows, ActiveId = current + 1 }; observed?.Invoke(state); return state;
    }
    public Task<bool> Approve(Step step, Control? target, CancellationToken token)
    {
        if (step.Action == "switch") target = new Control(step.Id, "Window", selected[step.Id - 1].Title, false);
        return Active.Approve(step, target, token);
    }
    public Task Execute(Step step, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (step.Action != "switch") return Active.Execute(step, token);
        current = step.Id - 1;
        report("Now controlling · " + selected[current].Title);
        return Task.CompletedTask;
    }
}
