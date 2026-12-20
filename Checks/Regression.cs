using DeskPilot;
using System.Net;
using System.Text.Json;

static class Regression
{
    sealed class Response(int status, string payload) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(payload) });
    }
    sealed class Changed(View state) : IDesktop
    {
        public int Count;
        public Task<View> Inspect(CancellationToken token) => Task.FromResult(Count == 0 ? state : state with
        {
            Controls = [state.Controls[0], state.Controls[1] with { Identity = "replacement" }]
        });
        public Task<Decision> Review(Proposal[] proposals, CancellationToken token) => Task.FromResult(new Decision(true));
        public Task Execute(Step step, CancellationToken token) { Count++; return Task.CompletedTask; }
    }
    public static async Task Run()
    {
        var original = new TargetIdentity(1, 2, "same", "document A");
        original.Require(original with { });
        foreach (var other in new[] { original with { Handle = 2 }, original with { Process = 3 }, original with { Document = "document B" }, original with { Title = "different" } })
        {
            try { original.Require(other); throw new Exception("Changed document accepted"); }
            catch (TargetChanged) { }
        }
        var view = new View("Same", [
            new(1,"Edit","City *",true){Identity="1"},
            new(2,"Edit","Name",true){Identity="2"},
            new(3,"Edit","Old",false){LocalValue="private"},
            new(4,"Edit","A",true),new(5,"Edit","A",true),
            new(6,"ComboBox","Job",false),new(7,"Edit","Locked",false,"read only"),
            new(8,"Edit","Inactive",false,"disabled")
        ], "fake", Width: 22, Height: 22);
        if (JsonSerializer.Serialize(view).Contains("private")) throw new Exception("Field value leaked");
        var job = new Job("City = X\nName = Y\nOld = Z\nA = B\nJob = C\nLocked = D\nInactive = E\nF = G\nMore =\nLast = H", "", 3, false);
        var local = new LocalForm();
        var changed = new Changed(view);
        var result = await Agent.Run(job, changed, local, _ => { }, default);
        if (changed.Count != 1 || !result.Contains("Field changed")) throw new Exception("Stale group executed");
        foreach (var text in new[] { "10 requested", "1 completed", "9 unresolved", "Ambiguous", "Occupied", "ReadOnly", "Disabled", "Unsupported", "InformationNeeded", "Last · Missing", "Name · SkippedForSafety" })
            if (!local.Summary().Contains(text)) throw new Exception("Incomplete summary " + text);
        var locked = new LocalForm();
        var one = job with { Goal = "Name = Q" };
        var edit = (await locked.Next(one, view, [], default)).Steps.Single();
        locked.Record(edit, FieldResult.Verified);
        foreach (var later in new[] { view with { Controls = [] }, view, view })
            if ((await locked.Next(one, later, [], default)).Steps.Any(s => s.Action == "set")) throw new Exception("Replayed a verified edit");
        foreach (var fail in new Exception[] { new TaskCanceledException(), new HttpRequestException("private") })
        {
            try { await ProviderErrors.Request(() => Task.FromException<Turn>(fail), default); throw new Exception("Provider error lost"); }
            catch (InvalidDataException e) when (!e.Message.Contains("private")) { }
        }
        var retry = new LocalForm();
        var already = await retry.Next(job with { Goal = "Old = private" }, view, [], default);
        if (already.Steps.Single().Action != "done" || !retry.Summary().Contains("AlreadyCorrect")) throw new Exception("Retry overwrote value");
        var a = new Step("click", "A", 1); var b = new Step("click", "B", 2);
        if (!(await Agent.Run(job with { Budget = 8 }, new Fake(view), new Script(a, b, a, b, a), _ => { }, default)).Contains("alternating"))
            throw new Exception("Alternating loop not recognized");
        foreach (var (code, body, hint) in new[]{
            (400,"{}","rejected"),(401,"{}","Authentication"),(403,"{}","Permission"),
            (404,"{}","model"),(408,"{}","timed out"),(429,"{}","Rate"),
            (429,"""{"error":{"code":"insufficient_quota"}}""","billing"),
            (500,"private","server error"),(502,"{}","server error"),(503,"{}","unavailable"),(504,"{}","unavailable"),
            (200,"broken","JSON"),(200,"{}","")})
        {
            using var client = new HttpClient(new Response(code, body));
            foreach (IPlanner planner in new IPlanner[] { new Gemini(client, "private", "gemini-test"), new OpenAiComputer(client, "private", "gpt-test") })
            {
                try { await planner.Next(job, view, [], default); throw new Exception("Expected provider failure"); }
                catch (InvalidDataException ex)
                {
                    if (!ex.Message.Contains(hint) || ex.Message.Contains("private") || code >= 500 && ex.Message.Contains("key"))
                        throw new Exception("Misclassified " + code);
                }
            }
        }
        Console.WriteLine("Grouped replacement, full offline report, privacy, retry, alternating loop and both provider classifications passed");
    }
}
