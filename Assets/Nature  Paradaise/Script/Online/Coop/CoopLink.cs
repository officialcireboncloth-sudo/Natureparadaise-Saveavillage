using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// The live connection of a shared farm. Reading and writing happen on worker threads; the game takes received
/// messages from <see cref="TryRead"/> on its own thread, so a slow network never holds up a frame.
/// </summary>
public sealed class CoopLink
{
    readonly ClientWebSocket socket = new();
    readonly ConcurrentQueue<string> inbox = new(), outbox = new();
    readonly SemaphoreSlim waiting = new(0);
    readonly CancellationTokenSource stop = new();
    volatile bool closed;

    public bool Closed => closed;
    /// <summary>What the server gave as reason (kicked, closed, full, ...); null when the connection simply broke.</summary>
    public string Reason { get; private set; }

    /// <summary>Null when the server could not be reached; the caller has asked over plain HTTP first why a door is shut.</summary>
    public static async Task<CoopLink> Open(string path)
    {
        string token = await OnlineSession.FreshToken();
        if (token == null) return null;
        var link = new CoopLink();
        link.socket.Options.SetRequestHeader("Authorization", "Bearer " + token);
        link.socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
        // http -> ws, https -> wss
        var address = new Uri("ws" + OnlineConfig.BaseUrl.Substring(4) + path);
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            await link.socket.ConnectAsync(address, limit.Token);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or IOException or InvalidOperationException or System.Net.Sockets.SocketException)
        {
            Debug.LogWarning("[COOP] Tidak tersambung: " + e.Message);
            link.socket.Dispose();
            return null;
        }
        _ = Task.Run(link.ReadLoop);
        _ = Task.Run(link.WriteLoop);
        return link;
    }

    public void Send(string to, string kind, string payload)
    {
        if (closed) return;
        outbox.Enqueue(to + "|" + kind + "|" + payload);
        waiting.Release();
    }

    /// <summary>True while messages pile up: positions may then be left out, changes to the farm never.</summary>
    public bool Busy => outbox.Count > 40;

    public bool TryRead(out string message) => inbox.TryDequeue(out message);

    public void Close()
    {
        if (closed) return;
        closed = true;
        _ = Task.Run(async () =>
        {
            // Give what was just said (a goodbye, a last change) a moment to leave.
            for (int i = 0; i < 20 && !outbox.IsEmpty; i++) await Task.Delay(50);
            try
            {
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                if (socket.State == WebSocketState.Open) await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", limit.Token);
            }
            catch (Exception) { /* already gone */ }
            stop.Cancel();
            socket.Dispose();
        });
    }

    async Task ReadLoop()
    {
        var buffer = new byte[32 * 1024];
        using var whole = new MemoryStream();
        try
        {
            while (true)
            {
                var part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), stop.Token);
                if (part.MessageType == WebSocketMessageType.Close) { Reason = socket.CloseStatusDescription; break; }
                whole.Write(buffer, 0, part.Count);
                if (!part.EndOfMessage) continue;
                inbox.Enqueue(Encoding.UTF8.GetString(whole.GetBuffer(), 0, (int)whole.Length));
                whole.SetLength(0);
            }
        }
        catch (Exception) { /* a broken connection ends the visit; Closed says so */ }
        closed = true;
        waiting.Release();
    }

    async Task WriteLoop()
    {
        try
        {
            while (true)
            {
                await waiting.WaitAsync(stop.Token);
                if (outbox.TryDequeue(out string message))
                    await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(message)), WebSocketMessageType.Text, true, stop.Token);
                else if (closed) return;
            }
        }
        catch (Exception) { closed = true; }
    }
}
