using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Quotes.Core;

public sealed class QuoteServer : IDisposable
{
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;
    private readonly ConcurrentDictionary<int, ClientConnection> _clients = new();
    private readonly ConcurrentDictionary<string, int> _quotesIssued = new(StringComparer.OrdinalIgnoreCase);

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private ServerOptions _options = new();
    private int _nextClientId;
    private int _activeClients;

    public bool IsRunning { get; private set; }
    public int Port { get; private set; }
    public int ActiveClients => Volatile.Read(ref _activeClients);

    public event Action<string>? Log;
    public event Action<int>? ActiveClientsChanged;

    public Task StartAsync(ServerOptions options)
    {
        if (IsRunning)
            throw new InvalidOperationException("Сервер уже запущен.");

        _options = options;
        _quotesIssued.Clear();
        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, options.Port);
        _listener.Start();

        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        IsRunning = true;

        RaiseLog($"Сервер запущен в {DateTime.Now:HH:mm:ss} на порту {Port}. " +
                 $"Максимум клиентов: {options.MaxClients}, лимит цитат на пользователя: {options.MaxQuotesPerUser}.");

        _ = AcceptLoopAsync(_listener, _cts.Token);
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        if (!IsRunning)
            return Task.CompletedTask;

        IsRunning = false;

        try
        {
            _cts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        _listener?.Stop();
        _listener = null;

        foreach (ClientConnection connection in _clients.Values)
        {
            try
            {
                connection.Client.Close();
            }
            catch
            {
            }
        }

        _cts?.Dispose();
        _cts = null;
        _clients.Clear();

        RaiseLog($"Сервер остановлен в {DateTime.Now:HH:mm:ss}.");
        RaiseActiveClientsChanged();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        try
        {
            StopAsync();
        }
        catch
        {
        }
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
                ServerOptions options = _options;
                _ = Task.Run(() => HandleClientAsync(client, options, token));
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
            RaiseLog($"Ошибка сокета: {ex.Message}");
        }
        finally
        {
            IsRunning = false;
        }
    }

    private async Task HandleClientAsync(TcpClient client, ServerOptions options, CancellationToken token)
    {
        int id = Interlocked.Increment(ref _nextClientId);
        string remote = GetRemoteAddress(client);
        var connection = new ClientConnection(id, remote, client);
        var issued = new List<string>();
        string? login = null;
        bool admitted = false;
        bool hasSlot = Interlocked.Increment(ref _activeClients) <= options.MaxClients;

        if (!hasSlot)
            Interlocked.Decrement(ref _activeClients);

        _clients[id] = connection;
        RaiseActiveClientsChanged();

        try
        {
            using (client)
            using (NetworkStream stream = client.GetStream())
            using (var reader = new StreamReader(stream, new UTF8Encoding(false), false, 1024, leaveOpen: true))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, leaveOpen: true)
                   {
                       NewLine = "\n",
                       AutoFlush = true
                   })
            {
                if (!hasSlot)
                {
                    RaiseLog($"Соединение #{id}: отказ в {DateTime.Now:HH:mm:ss} — достигнут лимит подключений " +
                             $"({options.MaxClients}). Адрес: {remote}.");

                    await writer.WriteLineAsync(QuoteProtocol.Busy(
                        $"Сервер под максимальной нагрузкой. Попробуйте подключиться через некоторое время " +
                        $"(допустимо не более {options.MaxClients} клиентов).")).ConfigureAwait(false);
                    return;
                }

                string? authLine = await reader.ReadLineAsync(token).ConfigureAwait(false);

                if (!TryAuthorize(authLine, options, out string loginName))
                {
                    RaiseLog($"Соединение #{id}: отказ в доступе в {DateTime.Now:HH:mm:ss} — неверное имя пользователя " +
                             $"или пароль. Адрес: {remote}.");

                    await writer.WriteLineAsync(QuoteProtocol.AuthFail(
                        "Неверное имя пользователя или пароль. Подключение невозможно.")).ConfigureAwait(false);
                    return;
                }

                admitted = true;
                login = loginName;
                await writer.WriteLineAsync(QuoteProtocol.AuthOk(login)).ConfigureAwait(false);
                RaiseLog($"Соединение #{id}: пользователь «{login}» подключился в {DateTime.Now:HH:mm:ss} с адреса {remote}.");

                while (!token.IsCancellationRequested)
                {
                    string? line = await reader.ReadLineAsync(token).ConfigureAwait(false);

                    if (line is null)
                        break;

                    var (head, _) = QuoteProtocol.Parse(line);

                    if (head.Equals(QuoteProtocol.GetCommand, StringComparison.OrdinalIgnoreCase))
                    {
                        int total = _quotesIssued.AddOrUpdate(login, 1, (_, current) => current + 1);

                        if (total > options.MaxQuotesPerUser)
                        {
                            await writer.WriteLineAsync(QuoteProtocol.Limit(
                                $"Достигнут лимит цитат для пользователя «{login}» ({options.MaxQuotesPerUser}). " +
                                "Соединение закрывается.")).ConfigureAwait(false);

                            RaiseLog($"Соединение #{id}: пользователь «{login}» достиг лимита цитат ({options.MaxQuotesPerUser}) " +
                                     $"в {DateTime.Now:HH:mm:ss}, соединение закрывается.");
                            break;
                        }

                        string quote = QuoteRepository.GetRandom();
                        issued.Add(quote);

                        await writer.WriteLineAsync(QuoteProtocol.Quote(quote)).ConfigureAwait(false);
                        RaiseLog($"Соединение #{id}: пользователю «{login}» выдана цитата " +
                                 $"({total} из {options.MaxQuotesPerUser}) в {DateTime.Now:HH:mm:ss}: {quote}");
                    }
                    else if (head.Equals(QuoteProtocol.QuitCommand, StringComparison.OrdinalIgnoreCase))
                    {
                        await writer.WriteLineAsync(QuoteProtocol.Bye("До свидания!")).ConfigureAwait(false);
                        break;
                    }
                    else
                    {
                        await writer.WriteLineAsync(QuoteProtocol.Error("Неизвестная команда.")).ConfigureAwait(false);
                    }
                }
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
        catch (SocketException)
        {
        }
        finally
        {
            if (admitted)
            {
                string who = login is null ? "неавторизованный клиент" : $"пользователь «{login}»";
                RaiseLog($"Соединение #{id}: {who} отключился в {DateTime.Now:HH:mm:ss}. " +
                         $"Выдано цитат за сеанс: {issued.Count}.");

                if (issued.Count > 0)
                {
                    RaiseLog($"Соединение #{id}: набор полученных цитат:");

                    foreach (string quote in issued)
                        RaiseLog($"    • {quote}");
                }
            }

            if (hasSlot)
                Interlocked.Decrement(ref _activeClients);

            _clients.TryRemove(id, out _);
            RaiseActiveClientsChanged();
        }
    }

    private static bool TryAuthorize(string? line, ServerOptions options, out string login)
    {
        login = string.Empty;

        if (string.IsNullOrWhiteSpace(line))
            return false;

        string[] parts = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length != 3)
            return false;

        if (!parts[0].Equals(QuoteProtocol.AuthCommand, StringComparison.OrdinalIgnoreCase))
            return false;

        if (!options.Users.TryGetValue(parts[1], out string? expected))
            return false;

        if (!string.Equals(expected, parts[2], StringComparison.Ordinal))
            return false;

        login = parts[1];
        return true;
    }

    private static string GetRemoteAddress(TcpClient client)
    {
        try
        {
            EndPoint? endPoint = client.Client.RemoteEndPoint;

            if (endPoint is IPEndPoint ip)
            {
                IPAddress address = ip.Address;

                if (address.IsIPv4MappedToIPv6)
                    address = address.MapToIPv4();

                return $"{address}:{ip.Port}";
            }

            return endPoint?.ToString() ?? "неизвестный адрес";
        }
        catch
        {
            return "неизвестный адрес";
        }
    }

    private void RaiseLog(string message) => Raise(() => Log?.Invoke(message));

    private void RaiseActiveClientsChanged()
    {
        int count = ActiveClients;
        Raise(() => ActiveClientsChanged?.Invoke(count));
    }

    private void Raise(Action action)
    {
        SynchronizationContext? context = _context;

        if (context is null)
            action();
        else
            context.Post(_ => action(), null);
    }

    private sealed class ClientConnection
    {
        public ClientConnection(int id, string remote, TcpClient client)
        {
            Id = id;
            Remote = remote;
            Client = client;
        }

        public int Id { get; }
        public string Remote { get; }
        public TcpClient Client { get; }
    }
}
