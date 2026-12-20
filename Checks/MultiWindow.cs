using DeskPilot;
using System.Net;
using System.Text.Json;

static class MultiWindow
{
    public static async Task Test()
    {
        var first = new Fake(new View("Reference", [], "aW1hZ2Ux", Width: 800, Height: 600));
        var second = new Fake(new View("Draft", [], "aW1hZ2Uy", Width: 600, Height: 400));
        var workspace = new Workspace([("Reference", first), ("Draft", second)], _ => { });
        var job = new Job("Check draft", "", 2, false);
        var handler = new Handler();
        using var client = new HttpClient(handler);
        var result = await Agent.Run(job, workspace, new OpenAiComputer(client, "fixture", "gpt-5.4"), _ => { }, default);
        if (!result.Contains("Draft visible") || first.Approvals != 1 || second.Approvals != 0 || handler.Calls != 2)
            throw new Exception("Cross-window request failed");
        handler.Calls = 0;
        handler.Selected = 7;
        try
        {
            await Agent.Run(job, workspace, new OpenAiComputer(client, "fixture", "gpt-5.4"), _ => { }, default);
            throw new Exception("Unapproved window accepted");
        }
        catch (InvalidDataException) { }
        Console.WriteLine("Computer window selection, function output and invalid target checks passed");
    }
    sealed class Handler : HttpMessageHandler
    {
        public int Calls;
        public int Selected = 2;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            using var doc = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            var root = doc.RootElement;
            var tool = root.GetProperty("tools")[1];
            var input = root.GetProperty("input");
            if (tool.GetProperty("name").GetString() != "switch_window") throw new Exception("Missing window switcher");
            if (++Calls == 2 && (input[0].GetProperty("type").GetString() != "function_call_output"
                || input[0].GetProperty("call_id").GetString() != "window_request"
                || !input[1].GetProperty("content")[0].GetProperty("image_url").GetString()!.EndsWith("aW1hZ2Uy")))
                throw new Exception("Updated image missing");
            var reply = Calls == 1 ? JsonSerializer.Serialize(new
            {
                id = "resp1",status = "completed",
                output = new[] {new { type = "function_call", name = "switch_window",call_id = "window_request",
                    arguments = JsonSerializer.Serialize(new {id = Selected}) }}
            }) : """
            {"status":"completed","output":[{"type":"message","content":[{"type":"output_text","text":"Draft visible"}]}]}
            """;
            return new(HttpStatusCode.OK) { Content = new StringContent(reply) };
        }
    }
}
