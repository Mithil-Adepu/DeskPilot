using System.Net;
using System.Text.Json;
using DeskPilot;

internal static class ComputerChecks
{
    public static async Task Run()
    {
        var v = new View("Example", [], "ZmFrZQ==", Width: 800, Height: 400);
        var job = new Job("Enter Pune", "", 2, false);
        var handler = new Handler();
        using var http = new HttpClient(handler);
        var planner = new OpenAiComputer(http, "test-only", "gpt-5.4");
        var batch = await planner.Next(job, v, [], default);
        if (batch.Steps.Length != 3 || batch.Steps[0].X != 500 || batch.Steps[0].Y != 250 || batch.Steps[1].Text != "Pune" || batch.Tokens != 123) throw new Exception("Bad computer action conversion");
        foreach (var s in batch.Steps) if (!Agent.RequiresApproval(s, v, true)) throw new Exception("Missing approval");
        var end = await planner.Next(job, v, [], default);
        if (end.Steps.Single().Action != "done" || handler.Count != 2) throw new Exception("Continuation failed");
        handler.Response = """{"status":"completed","output":[{"type":"computer_call","pending_safety_checks":[{"id":"abc"}]}]}""";
        if ((await planner.Next(job, v, [], default)).Steps.Single().Action != "help") throw new Exception("Unexpected safety acknowledgement");
        foreach (var action in new[]{
            """{"type":"click","x":800,"y":100}""",
            """{"type":"keypress","keys":["WIN","r"]}""",
            """{"type":"exec_py","code":"pass"}"""
        })
        {
            handler.Response = """{"status":"completed","id":"r","output":[{"type":"computer_call","call_id":"c","actions":[""" + action + "]}]}";
            try { await planner.Next(job, v, [], default); throw new Exception("Invalid computer input accepted"); } catch (InvalidDataException) { }
        }
        var fake = new Fake(v);
        try { await Agent.Run(job, fake, new Broken(), _ => { }, default); throw new Exception("Partial validation"); } catch (InvalidDataException) { }
        if (fake.Count != 0) throw new Exception("Invalid group partially executed");
        Console.WriteLine("Computer tool request, continuation, pixel mapping, handoff and preflight checks passed");
    }
    sealed class Broken : IPlanner
    {
        public Task<Turn> Next(Job job, View view, List<string> history, CancellationToken token) => Task.FromResult(new Turn([new("key", "Tab", Text: "Tab"), new("unknown", "Invalid")]));
    }
    sealed class Handler : HttpMessageHandler
    {
        public int Count;
        public string? Response;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var json = await request.Content!.ReadAsStringAsync(token);
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            if (request.RequestUri?.Host != "api.openai.com" || request.Headers.Authorization?.Scheme != "Bearer" || r.GetProperty("tools")[0].GetProperty("type").GetString() != "computer" || json.Contains("test-only")) throw new Exception("Incorrect OpenAI request");
            if (++Count > 1 && (r.GetProperty("previous_response_id").GetString() != "resp1" || r.GetProperty("input")[0].GetProperty("call_id").GetString() != "call1")) throw new Exception("Response state missing");
            var reply = Response ?? (Count == 1 ? """
            {"id":"resp1","status":"completed","usage":{"total_tokens":123},"output":[{"type":"computer_call","status":"completed","call_id":"call1","actions":[{"type":"click","x":400,"y":100,"button":"left"},{"type":"type","text":"Pune"},{"type":"keypress","keys":["TAB"]}]}]}
            """ : """
            {"id":"resp2","status":"completed","output":[{"type":"message","content":[{"type":"output_text","text":"Pune is visible."}]}]}
            """);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(reply) };
        }
    }
}
