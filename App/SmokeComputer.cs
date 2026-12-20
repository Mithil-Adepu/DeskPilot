using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Windows.Media.Imaging;

namespace DeskPilot;

// In-memory provider for --smoke-test only. It cannot make network requests.
internal sealed class SmokeComputer : HttpMessageHandler
{
    public int Requests { get; private set; }
    string? original;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        using var document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
        var root = document.RootElement;
        var input = root.GetProperty("input")[0];
        string reply;
        if (++Requests == 1)
        {
            original = input.GetProperty("content")[1].GetProperty("image_url").GetString()!;
            using var jpeg = new MemoryStream(Convert.FromBase64String(original.Split(',')[1]));
            var frame = BitmapFrame.Create(jpeg);
            // Click in the middle of the fixture editor, then replace its previous contents.
            reply = $$"""
            {"status":"completed","id":"response1","output":[{"type":"computer_call","call_id":"call1","actions":[
            {"type":"click","button":"left","x":{{frame.PixelWidth / 2}},"y":{{frame.PixelHeight * 57 / 100}}},
            {"type":"keypress","keys":["CTRL","A"]},{"type":"type","text":"Computer 83"}]}]}
            """;
        }
        else
        {
            if (Requests != 2 || root.GetProperty("previous_response_id").GetString() != "response1"
                || input.GetProperty("call_id").GetString() != "call1"
                || input.GetProperty("output").GetProperty("image_url").GetString() == original)
                throw new InvalidOperationException("Missing or unchanged screenshot continuation.");
            reply = """
            {"status":"completed","id":"response2","output":[{"type":"message","content":[{"type":"output_text","text":"Computer 83 visible"}]}]}
            """;
        }
        return new(HttpStatusCode.OK) { Content = new StringContent(reply) };
    }
}
