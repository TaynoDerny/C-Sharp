using Currency.Common;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows;

namespace Currency.Server;

public partial class MainWindow : Window
{
    const int PORT = 5000;
    const int MAX_CONNECTIONS = 5;
    const int MAX_REQUESTS_PER_SESSION = 10;
    const int BLOCK_TIME_SECONDS = 60;

    private TcpListener? _listener;
    private bool _isRunning;
    private ConcurrentDictionary<string, int> _activeClients = new();
    private ConcurrentDictionary<string, DateTime> _blockedIPs = new();

    public MainWindow()
    {
        InitializeComponent();


        Loaded += (_, _) => StartBtn_Click(this, new RoutedEventArgs());
    }

    private async void StartBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isRunning) return;
        _isRunning = true;
        StartBtn.IsEnabled = false;

        _listener = new TcpListener(IPAddress.Any, PORT);
        _listener.Start();
        Log($"Сервер запущен на порту {PORT}");

        _ = Task.Run(async () =>
        {
            while (_isRunning)
            {
                try
                {
                    var tcpClient = await _listener.AcceptTcpClientAsync();
                    _ = HandleClientAsync(tcpClient);
                }
                catch {  }
            }
        });
    }

    private async Task HandleClientAsync(TcpClient tcpClient)
    {
        var endpoint = tcpClient.Client.RemoteEndPoint?.ToString() ?? "unknown";
        var ip = (tcpClient.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "unknown";


        if (_blockedIPs.TryGetValue(ip, out var unblockTime) && DateTime.UtcNow < unblockTime)
        {
            await SendMessageAsync(tcpClient, "Сервер перегружен или превышен лимит. Попробуйте позже.");
            tcpClient.Close();
            return;
        }


        if (_activeClients.Count >= MAX_CONNECTIONS)
        {
            await SendMessageAsync(tcpClient, "Сервер под максимальной нагрузкой. Попробуйте позже.");
            tcpClient.Close();
            return;
        }

        Log($"Подключился клиент: {endpoint}");

        using var stream = tcpClient.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        using var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

        try
        {

            await writer.WriteLineAsync("AUTH");
            var authLine = await reader.ReadLineAsync();
            var auth = Protocol.Deserialize<AuthRequest>(authLine ?? "");

            if (auth?.Username != "admin" || auth.Password != "password")
            {
                await writer.WriteLineAsync("AUTH_FAILED");
                Log($"Ошибка авторизации: {endpoint}");
                return;
            }
            await writer.WriteLineAsync("AUTH_OK");
            Log($"Клиент {endpoint} авторизован");

            _activeClients.TryAdd(endpoint, 0);
            int requestCount = 0;

            while (true)
            {
                var line = await reader.ReadLineAsync();
                if (line == null) break;


                if (requestCount >= MAX_REQUESTS_PER_SESSION)
                {
                    await writer.WriteLineAsync("LIMIT_REACHED");
                    _blockedIPs[ip] = DateTime.UtcNow.AddSeconds(BLOCK_TIME_SECONDS);
                    Log($"Лимит запросов превышен: {endpoint}");
                    break;
                }

                var request = Protocol.Deserialize<RateRequest>(line);
                if (request == null) continue;

                decimal rate = GetRate(request.From, request.To);
                var response = new RateResponse($"{request.From}/{request.To}", rate);
                await writer.WriteLineAsync(Protocol.Serialize(response));
                requestCount++;
                Log($"Запрос от {endpoint}: {request.From}/{request.To} = {rate}");
            }
        }
        catch (Exception ex)
        {
            Log($"Ошибка с {endpoint}: {ex.Message}");
        }
        finally
        {
            _activeClients.TryRemove(endpoint, out _);
            tcpClient.Close();
            Log($"Клиент отключился: {endpoint}");
        }
    }

    private decimal GetRate(string from, string to)
    {
        return (from, to) switch
        {
            ("USD", "EUR") => 0.92m,
            ("EUR", "USD") => 1.09m,
            ("USD", "RUB") => 95.0m,
            _ => 1.0m
        };
    }

    private async Task SendMessageAsync(TcpClient client, string message)
    {
        using var stream = client.GetStream();
        using var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
        await writer.WriteLineAsync(message);
    }

    private void Log(string message)
    {
        Dispatcher.Invoke(() =>
        {
            LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\n");
            LogBox.ScrollToEnd();
        });
    }
}