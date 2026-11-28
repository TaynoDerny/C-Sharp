using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Sockets.Core;

public sealed class Peer : IDisposable
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;

    private TcpListener? _listener;
    private TcpClient? _client;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    private CancellationTokenSource? _cts;
    private volatile bool _connected;

    public bool IsListening { get; private set; }
    public bool IsConnected => _connected;
    public string? RemoteAddress { get; private set; }
    public int Port { get; private set; }

    public event Action<string>? MessageReceived;
    public event Action? Connected;
    public event Action? Disconnected;
    public event Action<string>? Error;

    public async Task StartServerAsync(int port)
    {
        if (IsListening)
            throw new InvalidOperationException("Сервер уже запущен.");

        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start();

        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        IsListening = true;

        _ = AcceptLoopAsync(_listener, _cts.Token);
        await Task.CompletedTask.ConfigureAwait(false);
    }

    public async Task ConnectAsync(string host, int port)
    {
        if (IsConnected)
            throw new InvalidOperationException("Соединение уже установлено.");

        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(host, port, _cts.Token).ConfigureAwait(false);
        }
        catch
        {
            client.Dispose();
            throw;
        }

        Port = port;
        _ = StartSession(client);
    }

    public async Task SendAsync(string message)
    {
        await _sendLock.WaitAsync().ConfigureAwait(false);
        try
        {
            StreamWriter? writer;
            lock (_gate)
            {
                writer = _writer;
            }

            if (writer is null)
                throw new InvalidOperationException("Нет активного соединения.");

            await writer.WriteLineAsync(message).ConfigureAwait(false);
            await writer.FlushAsync().ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public Task DisconnectAsync()
    {
        CloseSession();
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        IsListening = false;
        _cts?.Cancel();
        _listener?.Stop();
        _listener = null;
        CloseSession();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        IsListening = false;

        try
        {
            _cts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        _listener?.Stop();
        _listener = null;
        CloseSession();
        _cts?.Dispose();
        _sendLock.Dispose();
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);

                await StartSession(client).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (SocketException ex)
        {
            Raise(() => Error?.Invoke(ex.Message));
        }
        finally
        {
            IsListening = false;
        }
    }

    private Task StartSession(TcpClient client)
    {
        NetworkStream stream = client.GetStream();

        var reader = new StreamReader(stream, new UTF8Encoding(false), false, 1024, leaveOpen: true);
        var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, leaveOpen: true)
        {
            NewLine = "\n",
            AutoFlush = true
        };

        lock (_gate)
        {
            _client = client;
            _reader = reader;
            _writer = writer;
            _connected = true;

            IPAddress? remote = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
            if (remote is not null && remote.IsIPv4MappedToIPv6)
                remote = remote.MapToIPv4();

            RemoteAddress = remote?.ToString();
        }

        CancellationToken token = _cts?.Token ?? CancellationToken.None;
        Raise(() => Connected?.Invoke());
        return ReadLoopAsync(reader, token);
    }

    private async Task ReadLoopAsync(StreamReader reader, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                string? line = await reader.ReadLineAsync(token).ConfigureAwait(false);
                if (line is null)
                    break;

                Raise(() => MessageReceived?.Invoke(line));
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            CloseSession();
        }
    }

    private void CloseSession()
    {
        bool wasConnected;

        lock (_gate)
        {
            wasConnected = _connected;
            _connected = false;

            _client?.Dispose();
            _client = null;
            _reader = null;
            _writer = null;
        }

        if (wasConnected)
            Raise(() => Disconnected?.Invoke());
    }

    private void Raise(Action action)
    {
        SynchronizationContext? context = _context;

        if (context is null)
            action();
        else
            context.Post(_ => action(), null);
    }
}
