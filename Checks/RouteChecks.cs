using DeskPilot;
static class RouteChecks
{
    public static async Task Run()
    {
        if (Routing.Choose(3, "click Help", false) != Route.Command || Routing.Choose(3, "City = Pune", false) != Route.Forms ||
            Routing.Choose(3, "summarize this", false) != Route.Gemini || Routing.Choose(2, "unknown", false) != Route.Forms)
            throw new Exception("Incorrect provider route");
        var state = new View("Test", [new(1, "Text", "Next meeting today", false), new(2, "Edit", "Private", false)]);
        var result = await Agent.Run(new("read visible text", "", 1, false), new Fake(state), new LocalCommand(), _ => { }, default);
        if (!result.Contains("Next meeting") || result.Contains("Private")) throw new Exception("Local reading scope");
        var fake = new Fake(state with { Controls = [new(1, "Button", "Go", false), new(2, "Button", "Go", false)] });
        await Agent.Run(new("click Go", "", 3, true), fake, new LocalCommand(), _ => { }, default);
        if (fake.Count > 0) throw new Exception("Ambiguous command ran");
        Console.WriteLine("Local routing, text filtering and ambiguous controls passed");
    }
}
