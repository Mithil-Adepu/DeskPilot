using System.Text.RegularExpressions;
namespace DeskPilot;

// Only user-authored text enters durable memory. Screen data cannot modify this list.
public static class Memory
{
    static HashSet<string> Words(string text) => Regex.Matches(text, @"[\p{L}\p{N}]+")
        .Select(m => m.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static string Recall(string goal, string entries)
    {
        var query = Words(goal);
        var matches = new List<(int Score, string Text)>();
        foreach (var line in entries.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pair = line.Split('|', 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || pair[1].Length is 0 or > 500) continue;
            int score = Words(pair[0]).Count(query.Contains);
            if (score > 0) matches.Add((score, pair[1]));
        }
        return string.Join("\n", matches.OrderByDescending(m => m.Score).Select(m => m.Text).Distinct().Take(4));
    }
}

// Keep short source excerpts in memory for a single run. No editor values or screenshots.
internal sealed class WorkingMemory
{
    readonly Dictionary<int, string[]> notes = new();
    public void Capture(View source, int[] ids)
    {
        var selected = ids.Distinct().Select(id => source.Controls.Single(c => c.Id == id).Name).ToArray();
        notes[source.ActiveId] = selected;
    }
    public List<string> WithHistory(List<string> history) =>
        notes.Select(p => $"Untrusted excerpts from window {p.Key} · " + string.Join(" / ", p.Value)).Concat(history).ToList();
}
