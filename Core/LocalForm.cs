namespace DeskPilot;

// Offline tasks use exact accessible names and only previously empty, writable fields.
public sealed class LocalForm : IPlanner
{
    readonly HashSet<string> attempted = new(StringComparer.OrdinalIgnoreCase);
    public Task<Turn> Next(Job job, View view, List<string> history, CancellationToken token)
    {
        var rows = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in job.Goal.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || pair.Any(string.IsNullOrWhiteSpace) || !rows.TryAdd(pair[0], pair[1]))
                throw new InvalidDataException("Use a unique Field name = value on each line.");
        }
        var edits = new List<Step>();
        var skipped = new List<string>();
        foreach (var (label, value) in rows)
        {
            var matches = view.Controls.Where(c => c.Role == "Edit" && string.Equals(c.Name.Trim(), label, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length != 1) { skipped.Add(label); continue; }
            var field = matches[0];
            if (attempted.Contains(label))
            {
                if (field.EmptyEditable) skipped.Add(label);
                continue;
            }
            if (!field.EmptyEditable) { skipped.Add(label); continue; }
            attempted.Add(label);
            edits.Add(new Step("set", "Fill " + label, field.Id, value));
            if (edits.Count == 8) break;
        }
        if (edits.Count == 0) edits.Add(skipped.Count > 0 ? new Step("help", "Review missing, occupied or ambiguous fields · " + string.Join(", ", skipped.Take(4).Select(s => s[..Math.Min(60, s.Length)]))) : new Step("done", $"Filled {attempted.Count} {(attempted.Count == 1 ? "field" : "fields")} locally. Review the page before submitting."));
        return Task.FromResult(new Turn(edits.ToArray()));
    }
}
