using System.Windows;
using Parts.Common;

namespace Parts.Server;

public partial class MainWindow : Window
{
    private UdpPartsServer? _server;

    public MainWindow()
    {
        InitializeComponent();
    }

    private void StartBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_server != null) return;

        if (!int.TryParse(PortBox.Text, out var port) || port <= 0 || port > 65535)
        {
            Log("Некорректный порт.");
            return;
        }

        _server = new UdpPartsServer();

        if (int.TryParse(MaxClientsBox.Text, out var maxClients) && maxClients > 0)
            _server.MaxClients = maxClients;
        if (int.TryParse(MaxRequestsBox.Text, out var maxRequests) && maxRequests > 0)
            _server.MaxRequestsPerWindow = maxRequests;
        if (double.TryParse(WindowMinutesBox.Text, out var windowMinutes) && windowMinutes > 0)
            _server.RequestWindow = TimeSpan.FromMinutes(windowMinutes);

        _server.IdleTimeout = TimeSpan.FromMinutes(10);
        _server.Log += OnServerLog;

        StartBtn.IsEnabled = false;
        StopBtn.IsEnabled = true;
        Log("Сервер запускается на UDP-порту " + port);

        _ = _server.StartAsync(port);
    }

    private void StopBtn_Click(object sender, RoutedEventArgs e)
    {
        _server?.Stop();
        _server = null;
        StartBtn.IsEnabled = true;
        StopBtn.IsEnabled = false;
        Log("Сервер остановлен.");
    }

    private void OnServerLog(string line)
    {
        Dispatcher.BeginInvoke(() => Log(line));
    }

    private void Log(string message)
    {
        LogBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message + "\n");
        LogBox.ScrollToEnd();
    }
}
