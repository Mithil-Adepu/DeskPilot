using System.Net;
using DeskPilot;

static class Verification
{
    public static async Task Test()
    {
        var state = new View("Notes", [new Control(1, "Edit", "First name", true), new Control(2, "Edit", "City", true)]);
        var job = new Job("First name = Mira\nCity = Pune", "", 3, true, "Preview for Mira");
        var after = state with { Controls = [new Control(3, "Text", "Preview for Mira in Pune", false)] };
        var early = await Agent.Run(job, new Fake(after), new Script(), _ => { }, default);
        if (!early.StartsWith("Observed")) throw new Exception("Expected text did not stop the run");
        var unverified = await Agent.Run(job, new Fake(state), new Script(new Step("done", "Done")), _ => { }, default);
        if (!unverified.StartsWith("Unverified")) throw new Exception("Premature completion accepted");
        var planner = new LocalForm();
        var task = await planner.Next(job, state, [], default);
        if (task.Steps.Length != 2 || task.Steps[1].Text != "Pune") throw new Exception("Missed offline input");
        var closed = await new LocalForm().Next(job, state with { Controls = [new(1, "Edit", "City", false)] }, [], default);
        if (closed.Steps[0].Action != "help") throw new Exception("Occupied field should not be overwritten");
        var reply = new GeminiStub();
        using var http = new HttpClient(reply);
        var desktop = new Rerender(state, after);
        var result = await Agent.Run(job, desktop, new Gemini(http, "placeholder", "gemini-test"), _ => { }, default);
        if (!result.StartsWith("Observed") || reply.Calls != 2 || desktop.Count != 2) throw new Exception("Did not recover the stale field group");
        using var source = new CancellationTokenSource();
        var paused = new Fake(state);
        int count = 0;
        try
        {
            await Agent.Run(job, paused, new LocalForm(), _ => { }, source.Token, _ => { if (++count == 4) source.Cancel(); return Task.CompletedTask; });
            throw new Exception("Cancellation lost");
        }
        catch (OperationCanceledException) { }
        if (paused.Count != 0) throw new Exception("Input occurred after pause and cancellation");
        Console.WriteLine("Verified text, false completion, grouped edits, local matching, stale recovery and cancellation passed");
    }
    sealed class Rerender(View before, View after) : IDesktop
    {
        public int Count;
        bool stale = true;
        public Task<View> Inspect(CancellationToken t) => Task.FromResult(Count == 2 ? after : before);
        public Task<Decision> Review(Proposal[] proposals, CancellationToken t) => Task.FromResult(new Decision(false));
        public Task Execute(Step step, CancellationToken t)
        {
            if (stale) { stale = false; throw new StaleView("Replaced"); }
            Count++;
            return Task.CompletedTask;
        }
    }
    sealed class GeminiStub : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""
            {"candidates":[{"content":{"parts":[{"text":"[{\"Action\":\"set\",\"Id\":1,\"Text\":\"Mira\",\"Reason\":\"First name\"},{\"Action\":\"set\",\"Id\":2,\"Text\":\"Pune\",\"Reason\":\"City\"}]"}]}}],"usageMetadata":{"totalTokenCount":123}}
            """) });
        }
    }
}
