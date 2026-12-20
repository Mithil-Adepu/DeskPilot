using DeskPilot;
static class Reliability
{
    public static async Task Run()
    {
        foreach (var lag in new[] { 0, 1, 2, 3, 4, 5, 6 })
        {
            int writes = 0, reads = 0, elapsed = 0;
            try
            {
                await Settlement.Verify(() => writes++, () => reads++ >= lag ? Readback.Verified : Readback.Empty,
                    default, (ms, _) => { elapsed += ms; return Task.CompletedTask; });
                if (lag == 6) throw new Exception("Accepted rejected edit");
            }
            catch (Unconfirmed) when (lag == 6) { }
            if (writes != 1 || reads != Math.Min(6, lag + 1)) throw new Exception("Unexpected dispatch or read count");
            Console.WriteLine($"Synthetic readback lag {lag}, observed at schedule +{elapsed} ms, {writes} write");
        }
        foreach (var outcome in new[] { "cancel", "replace", "format", "throw" })
        {
            using var cts = new CancellationTokenSource();
            int writes = 0;
            try
            {
                await Settlement.Verify(() => writes++, () => outcome switch
                {
                    "replace" => Readback.Replaced,
                    "throw" => throw new InvalidOperationException(),
                    _ => Readback.Different
                }, cts.Token, (_, _) => { if (outcome == "cancel") cts.Cancel(); return Task.CompletedTask; });
                throw new Exception("Unexpected verification");
            }
            catch (Unconfirmed) { }
            if (writes != 1) throw new Exception("Duplicate input");
        }
    }
}
