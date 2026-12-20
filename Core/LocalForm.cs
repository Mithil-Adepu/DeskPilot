namespace DeskPilot;

public enum FieldResult
{
    Remaining, Verified, AlreadyCorrect, Occupied, Missing, Ambiguous, ReadOnly,
    Disabled, Unsupported, InformationNeeded, CheckValue, SkippedForSafety
}

public sealed class LocalForm : IPlanner
{
    readonly Dictionary<string, FieldResult> results = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<int, string> labels = new();
    readonly HashSet<string> written = new(StringComparer.OrdinalIgnoreCase);
    static string Label(string name) => name.Trim().TrimEnd('*', '✱').TrimEnd();

    public void Record(Step step, FieldResult result)
    {
        if (step.Action is "set" or "choose" && labels.TryGetValue(step.Id, out var label))
        {
            results[label] = result;
            if (result is FieldResult.Verified or FieldResult.CheckValue) written.Add(label);
        }
    }
    public string Summary()
    {
        int done = results.Values.Count(r => r is FieldResult.Verified or FieldResult.AlreadyCorrect);
        return $"{results.Count} requested · {done} completed · {results.Count - done} unresolved\n" +
            string.Join("\n", results.Select(p => $"{p.Key} · {p.Value}"));
    }

    public Task<Turn> Next(Job job, View view, List<string> history, CancellationToken token)
    {
        labels.Clear();
        var rows = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in job.Goal.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || Label(pair[0]).Length is 0 or > 130 || !rows.TryAdd(Label(pair[0]), pair[1]))
                throw new InvalidDataException("Use unique Field name = value lines with labels up to 130 characters.");
        }
        var edits = new List<Step>(); Step? choice = null;
        foreach (var (label, value) in rows)
        {
            token.ThrowIfCancellationRequested();
            var named = view.Controls.Where(c => string.Equals(Label(c.Name), label, StringComparison.OrdinalIgnoreCase)).ToArray();
            var fields = named.Where(c => c.Role is "Edit" or "RadioButton" or "CheckBox" or "ComboBox").ToArray();
            var field = fields.Length == 1 ? fields[0] : null;
            var prior = results.GetValueOrDefault(label);
            bool positive = string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase);
            bool selected = positive && field?.Role is "CheckBox" or "RadioButton" && field.State is "selected" or "On";
            bool canSelect = positive && (field is { Role: "CheckBox", State: "Off" } or { Role: "RadioButton", State: "not selected" })
                || field is { Role: "ComboBox", State: "empty" } && field.Options.Count(o => o == value) == 1;
            var result = value.Length == 0 ? FieldResult.InformationNeeded :
                fields.Length > 1 ? FieldResult.Ambiguous :
                field == null ? named.Any(c => c.Role is not ("Text" or "Heading")) ? FieldResult.Unsupported : FieldResult.Missing :
                field.LocalValue == value || selected ? prior == FieldResult.Verified ? prior : FieldResult.AlreadyCorrect :
                written.Contains(label) ? FieldResult.CheckValue :
                field.State == "disabled" ? FieldResult.Disabled :
                field.State == "read only" ? FieldResult.ReadOnly :
                field.State == "unsupported" ? FieldResult.Unsupported :
                field.Role != "Edit" && !canSelect ? field.State is "filled" or "On" or "selected" ? FieldResult.Occupied : FieldResult.Unsupported :
                !field.EmptyEditable && !canSelect ? FieldResult.Occupied :
                view.Truncated ? FieldResult.SkippedForSafety : FieldResult.Remaining;
            results[label] = result;
            if (result != FieldResult.Remaining || edits.Count >= 8) continue;
            labels[field!.Id] = label;
            if (canSelect)
            {
                choice ??= new Step("choose", "Review selection · " + label, field.Id, value);
                continue;
            }
            edits.Add(new Step("set", "Fill " + label, field.Id, value));
        }
        if (edits.Count == 0 && choice != null) edits.Add(choice);
        if (edits.Count == 0)
        {
            var count = results.Values.Count(r => r == FieldResult.Verified);
            edits.Add(results.Values.Any(r => r is not (FieldResult.Verified or FieldResult.AlreadyCorrect))
                ? new("help", "Review unresolved fields below. Scroll or complete manual controls and inspect again.")
                : new("done", $"Filled {count} {(count == 1 ? "field" : "fields")} locally. Review the page before submitting."));
        }
        return Task.FromResult(new Turn(edits.ToArray()));
    }
}
