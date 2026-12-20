using DeskPilot;
var timings = TrialReport.Summarize([new("A", true, 1, "Blocked", 32, 0), new("A", false, 1, "Pass", 222, 1), new("A", false, 2, "Pass", 111, 1), new("A", false, 3, "Failed", 5, 0)]);
if (!timings.Contains("1 blocked · p50 n/a") || !timings.Contains("2/3 passed · 0 blocked · p50 111 ms · p95 222 ms")) throw new Exception("Trial statistics");
Console.WriteLine("Browser timing summaries exclude blocked and failed trials");
await RouteChecks.Run();
await RecoveryChecks.Run();
await WorkflowChecks.Run();
await Navigation.Run();
await FileProviderChecks.Run();
FileChecks.Run();
await MemoryChecks.Run();
await Hiring.Run();
await Regression.Run();
await Reliability.Run();
await MultiWindow.Test();
await Steering.Test();
await Verification.Test();
await ComputerChecks.Run();
var v = new View("Notes", [new Control(1, "Edit", "Name", true), new Control(2, "Button", "Save", false)]);
void Check(bool ok) { if (!ok) throw new Exception("Check failed"); }
Check(!Agent.RequiresApproval(new("set", "fill", 1, "Test"), v, true));
Check(Agent.RequiresApproval(new("set", "fill", 1, "Test"), v, false));
Check(Agent.RequiresApproval(new("click", "click", 2), v, true));
foreach (var step in new Step[] { new("click", "bad", 99), new("shell", "bad"), new("set", "bad", 2, "hi"), new("point", "bad", X: 5, Y: 7), new("key", "bad", Text: "Win") })
{
    try { Agent.RequiresApproval(step, v, true); throw new Exception("Unexpected action"); } catch (InvalidDataException) { }
}
Console.WriteLine("Step validation and approval checks passed");

var first = new Fake(v);
var second = new Fake(v with { Window = "Browser" });
var workspace = new Workspace([("Notes", first), ("Browser", second)], Console.WriteLine);
var job = new Job("test", "", 4, false);
var result = await Agent.Run(job, workspace, new Script(new Step("switch", "Move", 2), new Step("set", "Fill", 1, "Sample"), new Step("done", "Finished")), Console.WriteLine, default);
Check(result.Contains("Finished") && first.Count == 0 && second.Count == 1 && first.Approvals == 1);
Check((await workspace.Inspect(default)).ActiveId == 2);
var refused = new Fake(v) { Accept = false };
await Agent.Run(job, refused, new Script(new Step("click", "Save", 2)), _ => { }, default);
Check(refused.Count == 0);
var repeated = new Fake(v);
var click = new Step("click", "click", 2);
Check((await Agent.Run(job, repeated, new Script(click, click, click), _ => { }, default)).Contains("repeated") && repeated.Count == 2);
Check((await Agent.Run(job with { Budget = 1 }, first, new Script(click), _ => { }, default)).Contains("limit"));
using var cts = new CancellationTokenSource();
cts.Cancel();
try { await Agent.Run(job, first, new Script(click), _ => { }, cts.Token); throw new Exception("Failed to stop"); } catch (OperationCanceledException) { }
using var http = new HttpClient(new Stub());
var answer = await new Gemini(http, "fixture", "gemini-test").Next(job, v with { Image = "ZmFrZQ==" }, [], default);
Check(answer.Steps.Single().Action == "done");
Console.WriteLine("Window switching, approval, loop, cancellation, budget and provider checks passed.");

sealed class Script(params Step[] steps) : IPlanner
{
    int i;
    public Task<Step> Plan(Job j, View v, List<string> history, CancellationToken t) => Task.FromResult(steps[i++]);
}
sealed class Fake(View view) : IDesktop
{
    public int Count, Approvals;
    public bool Accept = true;
    public Task<View> Inspect(CancellationToken token) => Task.FromResult(view);
    public Task<Decision> Review(Proposal[] proposals, CancellationToken token) { Approvals++; return Task.FromResult(new Decision(Accept)); }
    public Task Execute(Step step, CancellationToken token) { Count++; return Task.CompletedTask; }
}
sealed class Stub : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        string body = await request.Content!.ReadAsStringAsync(token);
        if (!body.Contains("image/jpeg") || body.Contains("fixture") || request.Headers.GetValues("x-goog-api-key").Single() != "fixture") throw new Exception("Bad request");
        return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("""
        {"candidates":[{"content":{"parts":[{"text":"{\"Action\":\"done\",\"Reason\":\"Visible\"}"}]}}]}
        """) };
    }
}
