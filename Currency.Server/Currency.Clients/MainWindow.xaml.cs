using System.Windows;
using Currency.Common;

namespace Currency.Clients;

public partial class MainWindow : Window
{
    private CurrencyClient? _client;
    private bool _isConnected;

    public MainWindow()
    {
        InitializeComponent();


        PassBox.Password = "password";
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (_isConnected) return;
        try
        {
            _client = new CurrencyClient();
            await _client.ConnectAsync(HostBox.Text, int.Parse(PortBox.Text));
            _isConnected = true;
            Log("Подключено к серверу.");

            var authLine = await _client.ReadLineAsync();
            if (authLine == "AUTH")
            {
                var auth = new AuthRequest(UserBox.Text, PassBox.Password);
                await _client.SendAsync(Protocol.Serialize(auth));
                var result = await _client.ReadLineAsync();

                if (result == "AUTH_OK")
                {
                    Log("Аутентификация успешна.");
                }
                else
                {
                    Log("Ошибка аутентификации.");
                    _isConnected = false;
                    _client.Dispose();
                }
            }
        }
        catch (Exception ex)
        {
            Log($"Ошибка подключения: {ex.Message}");
        }
    }

    private async void Request_Click(object sender, RoutedEventArgs e)
    {
        if (!_isConnected || _client == null) return;
        try
        {
            var request = new RateRequest(FromBox.Text.ToUpper(), ToBox.Text.ToUpper());
            await _client.SendAsync(Protocol.Serialize(request));
            var response = await _client.ReadLineAsync();

            if (response == "LIMIT_REACHED")
            {
                Log("Достигнут лимит запросов. Сессия закрыта.");
                _isConnected = false;
                _client.Dispose();
            }
            else
            {
                var rate = Protocol.Deserialize<RateResponse>(response ?? "");
                Log($"Курс {rate?.Pair}: {rate?.Rate}");
            }
        }
        catch (Exception ex)
        {
            Log($"Ошибка: {ex.Message}");
        }
    }

    private void Log(string message)
    {
        LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\n");
        LogBox.ScrollToEnd();
    }
}