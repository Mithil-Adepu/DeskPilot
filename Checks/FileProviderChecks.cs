using DeskPilot;
using System.Text.Json;
static class FileProviderChecks
{
    sealed class Stub(bool openAI) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var body = await request.Content!.ReadAsStringAsync(token);
            if (!body.Contains("memo.txt") || body.Contains("private") || body.Contains("fixture-key")) throw new Exception("Unexpected file context");
            string text = """{"actions":[{"kind":"write","source":0,"name":"brief.md","folder":"","text":"# Hello"}]}""";
            var content = new[] { new { text } };
            object response = openAI ? new { status = "completed", output = new[] { new { type = "message", content } } } : new { candidates = new[] { new { content = new { parts = content } } } };
            return new(System.Net.HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(response)) };
        }
    }
    public static async Task Run()
    {
        SelectedFile[] files = [new(1, "memo.txt", 7, null)];
        foreach (bool openAI in new[] { false, true })
        {
            using var client = new HttpClient(new Stub(openAI));
            var plan = await FilePlanner.Propose(client, openAI, "fixture-key", openAI ? "gpt-test" : "gemini-test", "Draft", files, default);
            if (plan.Single().Name != "brief.md") throw new Exception("Draft missing");
        }
        if (FilePlanner.Local(files, "sort", "", "").Single().Folder != "TXT") throw new Exception("Sort error");
        if (FilePlanner.Local([files[0] with { Content = "hello" }], "combine", "draft.txt", "").Single().Text != "memo.txt\nhello") throw new Exception("Combine error");
        Console.WriteLine("Simulated file plans and offline organization and drafting passed");
    }
}
