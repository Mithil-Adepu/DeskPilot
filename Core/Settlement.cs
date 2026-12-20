namespace DeskPilot;

public enum Readback { Verified, Empty, Different, Replaced }
public sealed class Unconfirmed(string message) : InvalidOperationException(message);

// Poll only observations. A failed call can have side effects even when it throws.
public static class Settlement
{
    public static async Task Verify(Action send, Func<Readback> observe, CancellationToken token,
        Func<int, CancellationToken, Task>? delay = null)
    {
        token.ThrowIfCancellationRequested();
        string reason;
        try
        {
            send();
            Readback last = Readback.Empty;
            foreach (var interval in new[] { 0, 25, 25, 50, 100, 200 })
            {
                if (interval > 0) await (delay ?? Task.Delay)(interval, token);
                token.ThrowIfCancellationRequested();
                last = observe();
                if (last == Readback.Verified) return;
                if (last == Readback.Replaced) break;
            }
            reason = last switch
            {
                Readback.Replaced => "Field identity changed.",
                Readback.Empty => "Verification timed out. The field may have rejected input.",
                _ => "The value differs or was reformatted."
            };
        }
        catch (OperationCanceledException) { reason = "Cancelled during verification."; }
        catch (Exception) { reason = "The target or accessibility provider became unavailable."; }
        throw new Unconfirmed(reason + " Input may have been applied. Check the field before retrying. No repeat sent.");
    }
}
