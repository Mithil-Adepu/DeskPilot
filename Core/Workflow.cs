namespace DeskPilot;

public sealed record Stage(string Goal, string Expected);
public sealed class RunMetrics
{
    public int Turns, Actions, Verified, Reviews;
    public long Tokens;
    public bool Observed;
    public string? Correction;
}
public sealed record WorkflowResult(int Completed, int Count, string Message);
public static class Workflow
{
    public static string Remaining(Stage[] stages, int completed)
    {
        if (completed < 0 || completed > stages.Length) throw new ArgumentOutOfRangeException(nameof(completed));
        return string.Join("\n", stages.Skip(completed).Select(s => $"{s.Goal}=>{s.Expected}"));
    }
    public static Stage[] Parse(string input)
    {
        var stages = input.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(line =>
        {
            var pair = line.Split("=>", 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || pair[0].Length == 0 || pair[1].Length is 0 or > 120)
                throw new InvalidDataException("Use one task => visible text per line. Every stage needs evidence.");
            return new Stage(pair[0], pair[1]);
        }).ToArray();
        if (stages.Length is 0 or > 12) throw new InvalidDataException("Use 1–12 stages.");
        return stages;
    }
    public static async Task<WorkflowResult> Run(Stage[] stages, Job job, IDesktop desktop, Func<IPlanner> create,
        RunMetrics metrics, Action<string> report, CancellationToken token, Func<CancellationToken, Task>? pause = null,
        Action<int>? completed = null)
    {
        int start = metrics.Turns;
        for (int i = 0; i < stages.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            int remaining = job.Budget - (metrics.Turns - start);
            if (remaining <= 0) return new(i, stages.Length, "Stopped at the shared request limit.");
            var stage = stages[i];
            report($"Stage {i + 1}/{stages.Length} · {stage.Goal} → {stage.Expected}");
            metrics.Observed = false;
            var result = await Agent.Run(job with { Goal = stage.Goal, Expected = stage.Expected, Budget = remaining, AutoFill = false },
                desktop, create(), report, token, pause, metrics);
            if (!metrics.Observed) return new(i, stages.Length, result);
            report(result);
            completed?.Invoke(i + 1);
        }
        return new(stages.Length, stages.Length, "All stage text checks matched. Verify any external outcome separately.");
    }
}
