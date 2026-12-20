namespace DeskPilot;

public enum Route { Forms, Command, Gemini, OpenAI }
public static class Routing
{
    public static Route Choose(int mode, string goal, bool sequence)
    {
        if (mode == 1) return Route.OpenAI;
        if (mode == 0 || sequence) return Route.Gemini;
        if (LocalCommand.Matches(goal)) return Route.Command;
        if (mode == 2 || goal.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .All(line => line.Contains('=') && !line.Contains("=>"))) return Route.Forms;
        return Route.Gemini;
    }
}

public sealed class LocalCommand : IPlanner
{
    static readonly string[] exact = ["read visible text", "scroll up", "scroll down", "next tab", "previous tab"];
    public static bool Matches(string goal)
    {
        var text = goal.Trim();
        return !text.Contains('\n') && (exact.Contains(text, StringComparer.OrdinalIgnoreCase) ||
            new[] { "click ", "find text " }.Any(s => text.StartsWith(s, StringComparison.OrdinalIgnoreCase) && !text.Contains('=')));
    }
    bool dispatched;
    public Task<Turn> Next(Job job, View view, List<string> history, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var goal = job.Goal.Trim();
        Task<Turn> Reply(Step s) => Task.FromResult(new Turn([s]));
        if (dispatched) return Reply(new("done", "Input dispatched. Review the current window."));
        dispatched = true;
        if (!Matches(goal)) return Reply(new("help", "Use a supported local command."));
        if (goal.StartsWith("click ", StringComparison.OrdinalIgnoreCase))
        {
            var hits = view.Controls.Where(c => c.Role is "Button" or "Hyperlink" or "MenuItem" or "TabItem" &&
                c.State != "disabled" && c.Name.Trim().Equals(goal[6..].Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            if (hits.Length != 1 || view.Truncated) return Reply(new("help", "Could not identify one unique visible target. Inspect locally."));
            return Reply(new("click", "Click the exact named control", hits[0].Id));
        }
        if (goal.StartsWith("scroll ", StringComparison.OrdinalIgnoreCase)) return Reply(new("scroll", "Scroll the active window", Text: goal[7..].ToLowerInvariant()));
        if (goal.EndsWith(" tab", StringComparison.OrdinalIgnoreCase) && !goal.StartsWith("find text ", StringComparison.OrdinalIgnoreCase))
            return Reply(view.Browser ? new("key", "Change the active tab", Text: goal.StartsWith("next", StringComparison.OrdinalIgnoreCase) ? "NextTab" : "PreviousTab") : new("help", "Choose a browser first."));
        var needle = goal.StartsWith("find text ", StringComparison.OrdinalIgnoreCase) ? goal[10..].Trim() : "";
        var lines = view.Controls.Where(c => c.Role is "Heading" or "Text" or "StatusBar" && c.Name.Contains(needle, StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Name).Distinct().ToArray();
        if (lines.Length == 0) return Reply(new("help", "No matching accessible text in the current view."));
        var result = string.Join("\n", lines);
        return Reply(new("done", result.Length > 2470 ? result[..2470] + "… [truncated]" : result));
    }
}
