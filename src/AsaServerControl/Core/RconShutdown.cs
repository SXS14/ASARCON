using System.IO;

namespace AsaServerControl.Core;

/// <summary>A server shutdown over authenticated RCON; independent of local files/processes.</summary>
public static class RconShutdown
{
    public static async Task SaveAndExitAsync(RconClient rcon, TimeSpan delay,
        Action<string> console, Action<string> activity, CancellationToken ct,
        Action? beforeExit = null)
    {
        if (!rcon.IsAuthenticated)
            throw new InvalidOperationException("Connect to RCON before saving and exiting the server.");
        if (delay < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(delay));

        console("> SaveWorld");
        string reply;
        try { reply = await rcon.ExecuteAsync("SaveWorld", ct, timeoutSeconds: 60); }
        catch (TimeoutException ex)
        { throw new TimeoutException("No complete RCON response to SaveWorld was received. DoExit was NOT sent. Verify your world save and reconnect before retrying.", ex); }
        console(string.IsNullOrWhiteSpace(reply) ? "(empty RCON response)" : reply);
        if (AsaRules.CommandRejected(reply))
            throw new IOException("Server rejected SaveWorld. DoExit was not sent. Review the RCON console.");
        activity($"SaveWorld returned; waiting {delay.TotalSeconds:0} seconds before shutdown. This is not a disk-write confirmation.");
        await Task.Delay(delay, ct);

        // A managed restart can additionally verify its previously captured local
        // process. The RCON-only Exit action supplies no such callback.
        beforeExit?.Invoke();
        activity("Sending DoExit via RCON and waiting for server reply or disconnect...");
        console("> DoExit");
        string exitReply;
        try
        {
            // Use the normal command/reply path, just like the manual RCON console.
            // Do not immediately close the socket after the command is written.
            exitReply = await rcon.ExecuteAsync("DoExit", ct, timeoutSeconds: 40, allowPeerClose: true);
        }
        catch (TimeoutException ex)
        {
            throw new TimeoutException("No complete response or disconnect to DoExit was received within 40 seconds; execution is uncertain. Check the server console; do not blindly retry.", ex);
        }
        console(string.IsNullOrWhiteSpace(exitReply)
            ? (rcon.IsAuthenticated ? "(empty RCON response)" : "(Server closed RCON connection after DoExit)")
            : exitReply);
        if (AsaRules.CommandRejected(exitReply))
            throw new IOException("Server rejected DoExit. Review the RCON console.");
        // When a server replies first, leave the authenticated socket intact
        // just as the manual console does. Polling will observe any later loss.
        activity(rcon.IsAuthenticated
            ? "DoExit response received. Verify shutdown in the server console."
            : "The server closed RCON after DoExit. Verify shutdown in the server console.");
    }
}
