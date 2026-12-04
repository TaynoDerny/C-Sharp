using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows;
using Parts.Common;

namespace Parts.Client;

public partial class MainWindow : Window
{
    private UdpClient? _udp;
    private string _name = "client1";

    public MainWindow()
    {
        InitializeComponent();
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_udp != null) return;

            if (!IPAddress.TryParse(HostBox.Text.Trim(), out var ip))
                ip = Dns.GetHostAddresses(HostBox.Text.Trim()).First(a => a.AddressFamily == AddressFamily.InterNetwork);

            if (!int.TryParse(PortBox.Text, out var port) || port <= 0 || port > 65535)
            {
                Log("Некорректный порт.");
                return;
            }

            _name = string.IsNullOrWhiteSpace(NameBox.Text) ? "client1" : NameBox.Text.Trim();

            _udp = new UdpClient(0);
            _udp.Connect(ip, port);

            var response = await SendAndWaitAsync(Protocol.Hello(_name));
            Log("Подключение -> " + (response ?? "(нет ответа)"));
        }
        catch (Exception ex)
        {
            Log("Ошибка подключения: " + ex.Message);
            _udp?.Dispose();
            _udp = null;
        }
    }

    private async void Request_Click(object sender, RoutedEventArgs e)
    {
        if (_udp == null) { Log("Сначала подключитесь."); return; }
        var part = PartBox.Text.Trim();
        if (string.IsNullOrEmpty(part)) { Log("Введите название запчасти."); return; }
        var response = await SendAndWaitAsync(Protocol.Price(part));
        Log("Запрос " + part + " -> " + (response ?? "(нет ответа)"));
    }

    private async void PartsList_Click(object sender, RoutedEventArgs e)
    {
        if (_udp == null) { Log("Сначала подключитесь."); return; }
        var response = await SendAndWaitAsync(Protocol.CmdParts);
        Log("Список -> " + (response ?? "(нет ответа)"));
    }

    private async void Disconnect_Click(object sender, RoutedEventArgs e)
    {
        if (_udp == null) return;
        try { await SendAndWaitAsync(Protocol.CmdBye); } catch { }
        _udp.Dispose();
        _udp = null;
        Log("Отключено.");
    }

    private async Task<string?> SendAndWaitAsync(string message)
    {
        if (_udp == null) return null;

        var data = Encoding.UTF8.GetBytes(message);
        await _udp.SendAsync(data, data.Length);

        using var cts = new CancellationTokenSource(3000);
        try
        {
            var result = await _udp.ReceiveAsync(cts.Token);
            return Encoding.UTF8.GetString(result.Buffer);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private void Log(string message)
    {
        LogBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message + "\n");
        LogBox.ScrollToEnd();
    }
}
