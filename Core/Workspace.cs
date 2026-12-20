namespace DeskPilot;

// Only the windows explicitly selected for this run can be addressed by the planner.
public sealed class Workspace((string Title, IDesktop Desktop)[] selected, Action<string> report, Action<View>? observed = null) : IDesktop
{
    public Func<int, CancellationToken, Task<(string Title, IDesktop Desktop)>>? Renew { get; init; }
    int current, epoch;
    bool navigation;
    IDesktop Active => selected[current].Desktop;
    public async Task<View> Inspect(CancellationToken token)
    {
        var canRenew = navigation;
        navigation = false;
        View view;
        try { view = await Active.Inspect(token); }
        catch (TargetChanged) when (canRenew && Renew != null)
        {
            var next = await Renew(current, token);
            token.ThrowIfCancellationRequested();
            selected[current] = next;
            epoch++;
            report("New document approved · automatic edits suspended");
            view = await Active.Inspect(token);
        }
        var windows = selected.Select((entry, index) => new WindowOption(index + 1, entry.Title)).ToArray();
        var state = view with { Windows = windows, ActiveId = current + 1, Epoch = epoch }; observed?.Invoke(state); return state;
    }
    public Task<Decision> Review(Proposal[] proposals, CancellationToken token) => Active.Review(proposals, token);
    public async Task Execute(Step step, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        navigation = false;
        if (step.Action != "switch")
        {
            await Active.Execute(step, token);
            navigation = step.Action is "click" or "point" or "double" || step.Action == "key" && step.Text is "Enter" or "NextTab" or "PreviousTab";
            return;
        }
        current = step.Id - 1;
        report("Now controlling · " + selected[current].Title);

    }
}
