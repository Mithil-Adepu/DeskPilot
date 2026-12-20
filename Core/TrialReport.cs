namespace DeskPilot;

public record Trial(string Browser, bool Auto, int Number, string Outcome, long Milliseconds, int Reviews);
public static class TrialReport
{
    public static string Summarize(IEnumerable<Trial> trials)
    {
        var lines = new List<string> { "Offline fixture · elapsed time includes browser startup. Percentiles cover successful runs only." };
        foreach (var group in trials.GroupBy(t => (t.Browser, t.Auto)))
        {
            var successes = group.Where(t => t.Outcome == "Pass").ToArray();
            var sorted = successes.Select(t => t.Milliseconds).Order().ToArray();
            var blocked = group.Count(t => t.Outcome.StartsWith("Blocked", StringComparison.Ordinal));
            string P(double p) => sorted.Length == 0 ? "n/a" : sorted[(int)Math.Ceiling(sorted.Length * p) - 1] + " ms";
            lines.Add($"{group.Key.Browser} · {(group.Key.Auto ? "automatic" : "reviewed")} · {sorted.Length}/{group.Count()} passed · {blocked} blocked · p50 {P(.5)} · p95 {P(.95)} · {successes.Sum(t => t.Reviews)} review callbacks on passes");
        }
        return string.Join(Environment.NewLine, lines);
    }
}
