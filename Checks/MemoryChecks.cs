using DeskPilot;

static class MemoryChecks
{
    sealed class Reader : IPlanner
    {
        public Task<Step> Plan(Job job, View view, List<string> history, CancellationToken token)
        {
            bool hasQuote = history.Any(h => h.Contains("Thursday"));
            if (history.Any(h => h.Contains("private")) || hasQuote != (view.ActiveId == 2))
                throw new Exception("Cross-window recall failed");
            return Task.FromResult(view.ActiveId == 1 ? new Step("switch", "Read document", 2, Keep: [1]) : new Step("done", "Thursday"));
        }
    }

    public static async Task Run()
    {
        const string notes = "summary | Prefer bullets\nsummary deadline | Lead with dates\ncode | private\nwrong syntax";
        if (Memory.Recall("Deadline SUMMARY", notes) != "Lead with dates\nPrefer bullets" || Memory.Recall("summaries", notes) != "")
            throw new Exception("Notes were unrelated or misranked");
        var first = new View("Schedule", [new(1, "Text", "Thursday", false), new(2, "Edit", "private", false)]);
        var second = new View("Draft", []);
        var planner = new Reader();
        for (int i = 0; i < 2; i++)
        {
            var desktop = new Workspace([("Schedule", new Fake(first)), ("Draft", new Fake(second))], _ => { });
            var v = await desktop.Inspect(default);
            foreach (var id in new[] { 2, 4 })
            {
                try { Agent.RequiresApproval(new Step("switch", "Read document", 2, Keep: [id]), v, false); throw new Exception("Unsupported note accepted"); }
                catch (InvalidDataException) { }
            }
            var result = await Agent.Run(new Job("Read", "", 2, false), desktop, planner, _ => { }, default);
            if (!result.Contains("Thursday")) throw new Exception("Recall failed");
        }
        Console.WriteLine("Relevant notes, cross-window excerpts, editor exclusion and fresh sessions passed");
    }
}
