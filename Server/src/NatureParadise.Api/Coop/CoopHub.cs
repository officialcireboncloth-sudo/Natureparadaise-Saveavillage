using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;

namespace NatureParadise.Api.Coop;

public static class CoopLimits
{
    public const int MaxGuests = 3;
    /// <summary>A gzipped copy of the host's farm.</summary>
    public const int MaxWorldBytes = 4 * 1024 * 1024;
    public const int MaxHostMessageBytes = 256 * 1024;
    public const int MaxGuestMessageBytes = 8 * 1024;
    public const int MessagesPerSecond = 60;
    public const int OutboxSize = 1024;
    /// <summary>One request for an answer at the door; the game asks again until the owner answers or it gives up.</summary>
    public static readonly TimeSpan KnockWait = TimeSpan.FromSeconds(5);
    /// <summary>After "no", and after being sent home, the same player cannot come straight back.</summary>
    public static readonly TimeSpan RefusedFor = TimeSpan.FromMinutes(1), KickedFor = TimeSpan.FromMinutes(10);
    /// <summary>Help waiting for one farm whose owner is away.</summary>
    public const int MaxHelpPerGuest = 400, MaxGiftsPerGuest = 20, MaxHelpPerFarm = 3000, MaxHelpPerRequest = 60, MaxHelpLength = 400;
}

/// <summary>One connected player. Everything sent to it goes through the outbox, so only one task writes to the socket.</summary>
public sealed class CoopMember(Guid id, string name, int avatar, bool isHost, WebSocket socket)
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
    public int Avatar { get; } = avatar;
    public bool IsHost { get; } = isHost;
    public WebSocket Socket { get; } = socket;
    public CancellationTokenSource Leave { get; } = new();
    /// <summary>Why the server ended the connection; sent as the close reason.</summary>
    public string? LeaveReason { get; private set; }

    readonly Channel<string> outbox = Channel.CreateBounded<string>(new BoundedChannelOptions(CoopLimits.OutboxSize) { SingleReader = true });

    /// <summary>A member too slow to keep up is dropped: skipping messages would leave it with a different farm.</summary>
    public void Send(string message)
    {
        if (!outbox.Writer.TryWrite(message)) Drop("too_slow");
    }

    public void Drop(string reason)
    {
        LeaveReason ??= reason;
        try { Leave.Cancel(); } catch (ObjectDisposedException) { }
    }

    public async Task WriteLoopAsync(CancellationToken ct)
    {
        await foreach (string message in outbox.Reader.ReadAllAsync(ct))
            await Socket.SendAsync(Encoding.UTF8.GetBytes(message), WebSocketMessageType.Text, true, ct);
    }
}

public enum KnockAnswer { Waiting, Allowed, Refused }

/// <summary>The farm of a player who is in the game now, with its guests and whoever is at the door. Lives only in memory.</summary>
public sealed class CoopRoom(CoopMember host, int maxGuests)
{
    readonly object gate = new();
    readonly Dictionary<Guid, CoopMember> guests = [];
    readonly Dictionary<Guid, DateTime> shutUntil = [];
    readonly HashSet<Guid> allowed = [];
    readonly Dictionary<Guid, Knock> knocks = [];

    sealed class Knock { public readonly TaskCompletionSource Answered = new(TaskCreationOptions.RunContinuationsAsynchronously); public int Waiting; }

    public CoopMember Host { get; } = host;
    public int MaxGuests { get; } = maxGuests;
    public byte[]? World { get; set; }

    public int GuestCount { get { lock (gate) return guests.Count; } }
    public bool HasGuest(Guid id) { lock (gate) return guests.ContainsKey(id); }
    /// <summary>Refused or sent home a moment ago.</summary>
    public bool IsShutFor(Guid id) { lock (gate) return shutUntil.TryGetValue(id, out var until) && until > DateTime.UtcNow; }
    public bool Allowed(Guid id) { lock (gate) return allowed.Contains(id); }

    /// <summary>Asks the owner to let someone in and waits a little for the answer.</summary>
    public async Task<KnockAnswer> KnockAsync(Guid id, string name, int avatar, CancellationToken ct)
    {
        Knock knock;
        bool first;
        lock (gate)
        {
            if (allowed.Contains(id)) return KnockAnswer.Allowed;
            first = !knocks.TryGetValue(id, out knock!);
            if (first) knocks[id] = knock = new Knock();
            knock.Waiting++;
        }
        if (first) Host.Send("server|knock|" + System.Text.Json.JsonSerializer.Serialize(new { id, name, avatar }));
        try { await knock.Answered.Task.WaitAsync(CoopLimits.KnockWait, ct); }
        catch (Exception e) when (e is TimeoutException or OperationCanceledException) { }
        finally { lock (gate) knock.Waiting--; }
        lock (gate)
        {
            if (allowed.Contains(id)) return KnockAnswer.Allowed;
            if (knock.Answered.Task.IsCompleted) return KnockAnswer.Refused;
        }
        // Whoever stopped asking has left: the question disappears from the owner's screen.
        _ = Task.Delay(TimeSpan.FromSeconds(3), CancellationToken.None).ContinueWith(_ => Forget(id, knock), TaskScheduler.Default);
        return KnockAnswer.Waiting;
    }

    void Forget(Guid id, Knock knock)
    {
        lock (gate)
        {
            if (knock.Waiting > 0 || knock.Answered.Task.IsCompleted || !knocks.TryGetValue(id, out var now) || now != knock) return;
            knocks.Remove(id);
        }
        Host.Send("server|unknock|" + System.Text.Json.JsonSerializer.Serialize(new { id }));
    }

    /// <summary>Only someone who is really at the door can be let in or refused.</summary>
    public void Answer(Guid id, bool yes)
    {
        lock (gate)
        {
            if (!knocks.Remove(id, out var knock)) return;
            if (yes) allowed.Add(id); else shutUntil[id] = DateTime.UtcNow + CoopLimits.RefusedFor;
            knock.Answered.TrySetResult();
        }
    }

    public bool TryEnter(CoopMember guest, out CoopMember? replaced)
    {
        lock (gate)
        {
            // The same player coming back after a lost connection takes over its own place.
            guests.TryGetValue(guest.Id, out replaced);
            if (replaced == null && guests.Count >= MaxGuests) return false;
            guests[guest.Id] = guest;
            // One yes is one visit; a lost connection may still come back while its place is held.
            allowed.Remove(guest.Id);
            return true;
        }
    }

    public bool Exit(CoopMember guest)
    {
        lock (gate) return guests.TryGetValue(guest.Id, out var now) && ReferenceEquals(now, guest) && guests.Remove(guest.Id);
    }

    public void Kick(Guid id)
    {
        CoopMember? guest;
        lock (gate) { shutUntil[id] = DateTime.UtcNow + CoopLimits.KickedFor; allowed.Remove(id); guests.TryGetValue(id, out guest); }
        guest?.Drop("kicked");
    }

    public CoopMember[] Guests() { lock (gate) return [.. guests.Values]; }

    public void ToOthers(Guid from, string message)
    {
        if (Host.Id != from) Host.Send(message);
        foreach (var guest in Guests()) if (guest.Id != from) guest.Send(message);
    }

    public void To(Guid id, string message)
    {
        if (Host.Id == id) { Host.Send(message); return; }
        CoopMember? guest;
        lock (gate) guests.TryGetValue(id, out guest);
        guest?.Send(message);
    }
}

/// <summary>
/// Farms whose owner is in the game, and the messages between their players. The host's game decides everything about its world; the server
/// only decides who may enter, stamps every message with its true sender and keeps guests to the messages meant for them.
/// Wire format, both ways: <c>who|kind|payload</c>. Sent, "who" is the receiver ("*" = everyone else, "host", or an id);
/// received, it is the sender ("server" for the hub itself).
/// </summary>
public sealed class CoopHub(ILogger<CoopHub> log)
{
    /// <summary>What a guest may send: moving, wanting to do something, emotes, talk, and asking for the world.</summary>
    static readonly HashSet<string> GuestKinds = ["mv", "do", "emote", "say", "ready"];

    readonly ConcurrentDictionary<Guid, CoopRoom> rooms = new();

    public CoopRoom? Find(Guid hostId) => rooms.TryGetValue(hostId, out var room) ? room : null;
    public IReadOnlyCollection<CoopRoom> Rooms => (IReadOnlyCollection<CoopRoom>)rooms.Values;
    public bool IsVisiting(Guid id) => rooms.Values.Any(r => r.HasGuest(id));

    public async Task HostAsync(CoopMember host, int maxGuests, CancellationToken ct)
    {
        var room = new CoopRoom(host, maxGuests);
        // Opening again (a reconnect, or another device) replaces the older room.
        if (rooms.TryGetValue(host.Id, out var old)) old.Host.Drop("replaced");
        rooms[host.Id] = room;
        log.LogInformation("Coop: {Host} ada di kebunnya.", host.Name);
        try
        {
            host.Send("server|open|" + System.Text.Json.JsonSerializer.Serialize(new { id = host.Id, name = host.Name, avatar = host.Avatar }));
            await RunAsync(host, text => FromHost(room, text), CoopLimits.MaxHostMessageBytes, ct);
        }
        finally
        {
            rooms.TryRemove(new KeyValuePair<Guid, CoopRoom>(host.Id, room));
            foreach (var guest in room.Guests()) guest.Drop("closed");
            log.LogInformation("Coop: {Host} meninggalkan kebunnya.", host.Name);
        }
    }

    public async Task VisitAsync(CoopRoom room, CoopMember guest, CancellationToken ct)
    {
        if (!room.TryEnter(guest, out var replaced)) { guest.Drop("full"); await CloseAsync(guest); return; }
        replaced?.Drop("replaced");
        try
        {
            guest.Send("server|open|" + System.Text.Json.JsonSerializer.Serialize(new { id = guest.Id, name = guest.Name, avatar = guest.Avatar, host = room.Host.Id, hostName = room.Host.Name, hostAvatar = room.Host.Avatar }));
            // Everyone meets everyone: the newcomer hears who is here, the others hear who came.
            foreach (var other in room.Guests()) if (other.Id != guest.Id) guest.Send(Joined(other));
            if (replaced == null) room.ToOthers(guest.Id, Joined(guest)); else room.Host.Send(Joined(guest));
            await RunAsync(guest, text => FromGuest(room, guest, text), CoopLimits.MaxGuestMessageBytes, ct);
        }
        finally
        {
            if (room.Exit(guest)) room.ToOthers(guest.Id, "server|left|" + System.Text.Json.JsonSerializer.Serialize(new { id = guest.Id, name = guest.Name }));
        }
    }

    static string Joined(CoopMember m) => "server|join|" + System.Text.Json.JsonSerializer.Serialize(new { id = m.Id, name = m.Name, avatar = m.Avatar });

    static void FromHost(CoopRoom room, string text)
    {
        if (!Split(text, out string to, out string kind, out string payload)) return;
        switch (kind)
        {
            case "kick": if (Guid.TryParse(payload, out var out_)) room.Kick(out_); return;
            case "let": case "deny": if (Guid.TryParse(payload, out var asking)) room.Answer(asking, kind == "let"); return;
        }
        string message = $"{room.Host.Id}|{kind}|{payload}";
        if (to == "*") room.ToOthers(room.Host.Id, message);
        else if (Guid.TryParse(to, out var id)) room.To(id, message);
    }

    static void FromGuest(CoopRoom room, CoopMember guest, string text)
    {
        if (!Split(text, out string to, out string kind, out string payload) || !GuestKinds.Contains(kind)) return;
        string message = $"{guest.Id}|{kind}|{payload}";
        // Wishes go to the host only; what everyone may see (moving, talking) goes to all.
        if (to == "*" && kind is "mv" or "emote" or "say") room.ToOthers(guest.Id, message);
        else room.Host.Send(message);
    }

    static bool Split(string text, out string who, out string kind, out string payload)
    {
        who = kind = payload = "";
        int a = text.IndexOf('|');
        int b = a < 0 ? -1 : text.IndexOf('|', a + 1);
        if (b < 0) return false;
        who = text[..a]; kind = text[(a + 1)..b]; payload = text[(b + 1)..];
        return kind.Length is > 0 and <= 16;
    }

    static async Task RunAsync(CoopMember member, Action<string> receive, int maxBytes, CancellationToken aborted)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(aborted, member.Leave.Token);
        var writing = member.WriteLoopAsync(stop.Token);
        try { await ReadLoopAsync(member, receive, maxBytes, stop.Token); }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException or IOException) { }
        finally
        {
            stop.Cancel();
            try { await writing; } catch (Exception e) when (e is OperationCanceledException or WebSocketException or IOException or ObjectDisposedException) { }
            await CloseAsync(member);
        }
    }

    static async Task ReadLoopAsync(CoopMember member, Action<string> receive, int maxBytes, CancellationToken ct)
    {
        var buffer = new byte[16 * 1024];
        using var whole = new MemoryStream();
        double allowance = CoopLimits.MessagesPerSecond * 2;
        long last = Environment.TickCount64;
        var left = Task.Delay(Timeout.Infinite, ct);
        while (true)
        {
            // Cancelling a pending receive aborts the socket, and the close reason would never arrive; so wait beside it.
            var pending = member.Socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
            if (await Task.WhenAny(pending, left) == left)
            {
                _ = pending.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                return;
            }
            var part = await pending;
            if (part.MessageType == WebSocketMessageType.Close) return;
            whole.Write(buffer, 0, part.Count);
            if (whole.Length > maxBytes) { member.Drop("too_large"); return; }
            if (!part.EndOfMessage) continue;

            long now = Environment.TickCount64;
            allowance = Math.Min(CoopLimits.MessagesPerSecond * 2, allowance + (now - last) * CoopLimits.MessagesPerSecond / 1000.0);
            last = now;
            if (--allowance < 0) { member.Drop("too_many"); return; }
            if (part.MessageType == WebSocketMessageType.Text) receive(Encoding.UTF8.GetString(whole.GetBuffer(), 0, (int)whole.Length));
            whole.SetLength(0);
        }
    }

    static async Task CloseAsync(CoopMember member)
    {
        if (member.Socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived)) return;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try { await member.Socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, member.LeaveReason ?? "bye", limit.Token); }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException or IOException or ObjectDisposedException) { }
    }
}
