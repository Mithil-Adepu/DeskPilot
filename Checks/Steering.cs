using DeskPilot;
using System.Net;
using System.Text.Json;

static class Steering
{
    public static async Task Test()
    {
        var view = new View("Draft", [new Control(1, "Edit", "City", true), new Control(2, "Edit", "State", true)],
            "ZmFrZQ==", Width: 400, Height: 300);
        var desktop = new Fake(view);
        await Agent.Run(new("City = Pune\nState = Maharashtra", "", 1, false), desktop, new LocalForm(), _ => { }, default);
        if (desktop.Approvals != 1 || desktop.Count != 2) throw new Exception("Field group review failed");
        var surface = new SteeringDesktop(view);
        var handler = new SteeringHandler();
        using var client = new HttpClient(handler);
        var agent = new OpenAiComputer(client, "fixture", "gpt-5.4");
        var result = await Agent.Run(new("Fill city", "", 3, false), surface, agent, _ => { }, default);
        if (handler.Requests != 2 || !result.Contains("Replanned") || surface.Reviews != 1)
            throw new Exception("Correction did not preserve the computer session");
        Console.WriteLine("Group approvals, rejection and follow-up instructions passed");
    }
    sealed class SteeringDesktop(View state) : IDesktop
    {
        public int Reviews;
        public Task<View> Inspect(CancellationToken token) => Task.FromResult(state);
        public Task<Decision> Review(Proposal[] proposals, CancellationToken token)
        {
            if (proposals.Length != 1 || proposals[0].Step.Action != "point") throw new Exception("Click was combined with other actions");
            Reviews++;
            return Task.FromResult(new Decision(false, "Leave city blank"));
        }
        public Task Execute(Step step, CancellationToken token) => throw new Exception("Rejected actions ran");
    }
    sealed class SteeringHandler : HttpMessageHandler
    {
        public int Requests;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            using var doc = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            var input = doc.RootElement.GetProperty("input");
            if (++Requests == 2 && (input[0].GetProperty("call_id").GetString() != "c1"
                || !input[1].GetProperty("content").GetString()!.Contains("Leave city blank")))
                throw new Exception("Missing revised task");
            var reply = Requests == 1 ? """
              {"id":"r1","status":"completed","output":[{"type":"computer_call","call_id":"c1","actions":[{"type":"click","x":2,"y":3},{"type":"type","text":"Pune"}]}]}
              """ : """
              {"status":"completed","output":[{"type":"message","content":[{"type":"output_text","text":"Replanned"}]}]}
              """;
            return new(HttpStatusCode.OK) { Content = new StringContent(reply) };
        }
    }
}
