using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Parts.Common;

public sealed class UdpPartsServer : IDisposable
{
    public int MaxRequestsPerWindow { get; set; } = 10;
    public TimeSpan RequestWindow { get; set; } = TimeSpan.FromHours(1);
    public int MaxClients { get; set; } = 50;
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromMinutes(10);
    public string LogFilePath { get; set; } = Path.Combine(AppContext.BaseDirectory, "server.log");

    public event Action<string>? Log;

    private UdpClient? _udp;
    private CancellationTokenSource? _cts;
    private Timer? _sweepTimer;
    private StreamWriter? _logWriter;
    private readonly object _logLock = new();
    private readonly ConcurrentDictionary<string, ClientSession> _sessions = new();

    public int ConnectedClients => _sessions.Count;

    public async Task StartAsync(int port)
    {
        _udp = new UdpClient(port);
        _cts = new CancellationTokenSource();
        _logWriter = new StreamWriter(new FileStream(LogFilePath, FileMode.Append, FileAccess.Write, FileShare.Read))
        {
            AutoFlush = true
        };
        _sweepTimer = new Timer(_ => SweepIdle(), null, IdleTimeout, TimeSpan.FromSeconds(30));
        EmitLog("-", "-", "server-start", "port=" + port);
        await Task.Run(() => ReceiveLoopAsync(_cts.Token)).ConfigureAwait(false);
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        try { _sweepTimer?.Dispose(); } catch { }
        _sweepTimer = null;
        try { _udp?.Close(); } catch { }
        try { _udp?.Dispose(); } catch { }
        _udp = null;
        EmitLog("-", "-", "server-stop", string.Empty);
        try { _logWriter?.Flush(); _logWriter?.Dispose(); } catch { }
        _logWriter = null;
        _sessions.Clear();
    }

    public void Dispose() => Stop();

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var result = await _udp!.ReceiveAsync(ct).ConfigureAwait(false);
                var remote = result.RemoteEndPoint;
                var message = Encoding.UTF8.GetString(result.Buffer);
                await HandleAsync(remote, message).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException ex)
            {
                EmitLog("-", "-", "socket-error", ex.Message);
            }
            catch (Exception ex)
            {
                EmitLog("-", "-", "error", ex.Message);
            }
        }
    }

    private async Task HandleAsync(IPEndPoint remote, string message)
    {
        var key = remote.ToString();
        var parts = Protocol.Split(message);
        var cmd = parts.Length > 0 ? parts[0].ToUpperInvariant() : string.Empty;
        var now = DateTime.UtcNow;

        if (!_sessions.TryGetValue(key, out var session))
        {
            if (_sessions.Count >= MaxClients)
            {
                await SendAsync(remote, Protocol.MsgReject + Protocol.Sep + "server full (max clients=" + MaxClients + ")").ConfigureAwait(false);
                EmitLog(key, "-", "rejected-max-clients", message);
                return;
            }
            session = new ClientSession
            {
                Key = key,
                Endpoint = key,
                Name = key,
                ConnectedAtUtc = now,
                LastSeenUtc = now
            };
            _sessions[key] = session;
            EmitLog(key, session.Name, "connected", "clients=" + _sessions.Count);
        }

        session.LastSeenUtc = now;

        switch (cmd)
        {
            case Protocol.CmdHello:
                session.Name = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1].Trim() : key;
                EmitLog(key, session.Name, "hello", message);
                await SendAsync(remote, Protocol.MsgWelcome + Protocol.Sep + session.Name).ConfigureAwait(false);
                break;

            case Protocol.CmdPrice:
            {
                var part = parts.Length > 1 ? parts[1].Trim() : string.Empty;
                if (!CheckRate(session))
                {
                    await SendAsync(remote, Protocol.MsgReject + Protocol.Sep + "limit " + MaxRequestsPerWindow + " requests per " + RequestWindow.TotalMinutes + " min").ConfigureAwait(false);
                    EmitLog(key, session.Name, "rejected-rate-limit", part);
                    break;
                }
                if (PartCatalog.TryGetPrice(part, out var price))
                {
                    await SendAsync(remote, Protocol.MsgPrice + Protocol.Sep + part + Protocol.Sep + price).ConfigureAwait(false);
                    EmitLog(key, session.Name, "price-request", part + " -> " + price);
                }
                else
                {
                    await SendAsync(remote, Protocol.MsgUnknown + Protocol.Sep + part).ConfigureAwait(false);
                    EmitLog(key, session.Name, "unknown-part", part);
                }
                break;
            }

            case Protocol.CmdParts:
            {
                if (!CheckRate(session))
                {
                    await SendAsync(remote, Protocol.MsgReject + Protocol.Sep + "limit " + MaxRequestsPerWindow + " requests per " + RequestWindow.TotalMinutes + " min").ConfigureAwait(false);
                    EmitLog(key, session.Name, "rejected-rate-limit", "PARTS");
                    break;
                }
                var list = string.Join(";", PartCatalog.All.Select(kv => kv.Key + "=" + kv.Value));
                await SendAsync(remote, Protocol.MsgParts + Protocol.Sep + list).ConfigureAwait(false);
                EmitLog(key, session.Name, "parts-request", "list");
                break;
            }

            case Protocol.CmdBye:
                _sessions.TryRemove(key, out _);
                await SendAsync(remote, Protocol.MsgBye).ConfigureAwait(false);
                EmitLog(key, session.Name, "disconnected", "BYE; clients=" + _sessions.Count);
                break;

            default:
                await SendAsync(remote, Protocol.MsgError + Protocol.Sep + "unknown command").ConfigureAwait(false);
                EmitLog(key, session.Name, "unknown-command", message);
                break;
        }
    }

    private bool CheckRate(ClientSession s)
    {
        var now = DateTime.UtcNow;
        var cutoff = now - RequestWindow;
        while (s.RequestTimes.Count > 0 && s.RequestTimes.Peek() < cutoff)
            s.RequestTimes.Dequeue();
        if (s.RequestTimes.Count >= MaxRequestsPerWindow)
            return false;
        s.RequestTimes.Enqueue(now);
        return true;
    }

    private async Task SendAsync(IPEndPoint remote, string message)
    {
        if (_udp == null) return;
        var data = Encoding.UTF8.GetBytes(message);
        await _udp.SendAsync(data, data.Length, remote).ConfigureAwait(false);
    }

    private void SweepIdle()
    {
        var cutoff = DateTime.UtcNow - IdleTimeout;
        foreach (var kv in _sessions)
        {
            if (kv.Value.LastSeenUtc < cutoff && _sessions.TryRemove(kv.Key, out var s))
                EmitLog(kv.Key, s.Name, "disconnected-idle", "idle " + IdleTimeout.TotalMinutes + " min; clients=" + _sessions.Count);
        }
    }

    private void EmitLog(string key, string name, string eventType, string details)
    {
        var line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ";" + key + ";" + name + ";" + eventType + ";" + details;
        try { Log?.Invoke(line); } catch { }
        lock (_logLock)
        {
            try { _logWriter?.WriteLine(line); } catch { }
        }
    }
}
