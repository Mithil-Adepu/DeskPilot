namespace DeskPilot;

public record Decision(bool Allow, string Correction = "", bool Rescan = false);
public record Proposal(Step Step, Control? Target)
{
    public static Proposal[] Build(Step[] steps, int start, View view)
    {
        // Only combine independent empty fields or a single select-and-replace gesture.
        // A click, Enter or window switch always gets a separate review.
        int length = 1;
        if (start == 0 && steps.All(s => s.Action == "set" &&
            view.Controls.Any(c => c.Id == s.Id && c.EmptyEditable))
            && steps.Select(s => s.Id).Distinct().Count() == steps.Length)
            length = steps.Length;
        if (start + 1 < steps.Length && steps[start] is { Action: "key", Text: "SelectAll" }
            && steps[start + 1].Action == "type")
            length = 2;
        return steps[start..(start + length)].Select(s =>
        {
            var target = s.Action == "switch"
                ? new Control(s.Id, "Window", view.Windows!.Single(w => w.Id == s.Id).Title, false)
                : view.Controls.FirstOrDefault(c => c.Id == s.Id);
            if (s.Action == "switch" && s.Keep is { Length: > 0 })
                s = s with { Reason = s.Reason + "\nKeep during this task · " + string.Join(" / ", s.Keep.Select(id => view.Controls.Single(c => c.Id == id).Name)) };
            return new Proposal(s, target);
        }).ToArray();
    }
}
