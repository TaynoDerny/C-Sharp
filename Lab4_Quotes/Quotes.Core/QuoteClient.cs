using System.Net.Sockets;
using System.Text;

namespace Quotes.Core;

public enum QuoteConnectStatus
{
    Success,
    InvalidCredentials,
    ServerBusy,
    Unavailable
}

public enum QuoteRequestStatus
{
    Success,
    LimitReached,
    ServerClosed,
    ConnectionLost,
    Error
}

public sealed record QuoteConnectResult(QuoteConnectStatus Status, string Message);

public sealed record QuoteResult(QuoteRequestStatus Status, string Message);

public sealed class QuoteClient : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    private TcpClient? _client;
    private StreamReader? _reader;
    private StreamWriter? _writer;

    public bool IsConnected { get; private set; }
    public string? Login { get; private set; }

    public async Task<QuoteConnectResult> ConnectAsync(
        string host,
        int port,
        string login,
        string password,
        CancellationToken token = default)
    {
        await _gate.WaitAsync(token).ConfigureAwait(false);

        try
        {
            Close();

            var client = new TcpClient();

            try
            {
                await client.ConnectAsync(host, port, token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                client.Dispose();
                return new QuoteConnectResult(QuoteConnectStatus.Unavailable,
                    $"Не удалось подключиться к {host}:{port}. {ex.Message}");
            }

            NetworkStream stream = client.GetStream();
            var reader = new StreamReader(stream, new UTF8Encoding(false), false, 1024, leaveOpen: true);
            var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, leaveOpen: true)
            {
                NewLine = "\n",
                AutoFlush = true
            };

            try
            {
                await writer.WriteLineAsync(QuoteProtocol.Auth(login, password)).ConfigureAwait(false);
                string? response = await reader.ReadLineAsync(token).ConfigureAwait(false);

                if (response is null)
                {
                    client.Dispose();
                    return new QuoteConnectResult(QuoteConnectStatus.Unavailable, "Сервер закрыл соединение.");
                }

                var (head, body) = QuoteProtocol.Parse(response);

                if (head.Equals(QuoteProtocol.AuthOkPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    _client = client;
                    _reader = reader;
                    _writer = writer;
                    Login = login;
                    IsConnected = true;
                    return new QuoteConnectResult(QuoteConnectStatus.Success,
                        $"Подключено. Пользователь: {login}.");
                }

                client.Dispose();

                if (head.Equals(QuoteProtocol.AuthFailPrefix, StringComparison.OrdinalIgnoreCase))
                    return new QuoteConnectResult(QuoteConnectStatus.InvalidCredentials, body);

                if (head.Equals(QuoteProtocol.BusyPrefix, StringComparison.OrdinalIgnoreCase))
                    return new QuoteConnectResult(QuoteConnectStatus.ServerBusy, body);

                return new QuoteConnectResult(QuoteConnectStatus.Unavailable,
                    $"Неожиданный ответ сервера: {response}");
            }
            catch (Exception ex)
            {
                client.Dispose();
                return new QuoteConnectResult(QuoteConnectStatus.Unavailable,
                    $"Ошибка подключения: {ex.Message}");
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<QuoteResult> GetQuoteAsync(CancellationToken token = default)
    {
        await _gate.WaitAsync(token).ConfigureAwait(false);

        try
        {
            if (!IsConnected || _reader is null || _writer is null)
                return new QuoteResult(QuoteRequestStatus.Error, "Нет активного подключения.");

            try
            {
                await _writer.WriteLineAsync(QuoteProtocol.GetCommand).ConfigureAwait(false);
                string? line = await _reader.ReadLineAsync(token).ConfigureAwait(false);

                if (line is null)
                {
                    Close();
                    return new QuoteResult(QuoteRequestStatus.ConnectionLost, "Сервер закрыл соединение.");
                }

                var (head, body) = QuoteProtocol.Parse(line);

                if (head.Equals(QuoteProtocol.QuotePrefix, StringComparison.OrdinalIgnoreCase))
                    return new QuoteResult(QuoteRequestStatus.Success, body);

                Close();

                if (head.Equals(QuoteProtocol.LimitPrefix, StringComparison.OrdinalIgnoreCase))
                    return new QuoteResult(QuoteRequestStatus.LimitReached, body);

                if (head.Equals(QuoteProtocol.ByePrefix, StringComparison.OrdinalIgnoreCase))
                    return new QuoteResult(QuoteRequestStatus.ServerClosed, body);

                if (head.Equals(QuoteProtocol.ErrorPrefix, StringComparison.OrdinalIgnoreCase))
                    return new QuoteResult(QuoteRequestStatus.Error, body);

                return new QuoteResult(QuoteRequestStatus.Error, $"Неизвестный ответ сервера: {line}");
            }
            catch (Exception ex)
            {
                Close();
                return new QuoteResult(QuoteRequestStatus.ConnectionLost,
                    $"Соединение потеряно: {ex.Message}");
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DisconnectAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            if (IsConnected)
            {
                try
                {
                    if (_writer is not null)
                    {
                        await _writer.WriteLineAsync(QuoteProtocol.QuitCommand).ConfigureAwait(false);

                        if (_reader is not null)
                        {
                            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                            await _reader.ReadLineAsync(cts.Token).ConfigureAwait(false);
                        }
                    }
                }
                catch
                {
                }
            }

            Close();
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        Close();
        _gate.Dispose();
    }

    private void Close()
    {
        _client?.Dispose();
        _client = null;
        _reader = null;
        _writer = null;
        Login = null;
        IsConnected = false;
    }
}
