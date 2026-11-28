using System;
using System.Threading.Tasks;
using System.Windows;
using Sockets.Core;

namespace Task2.Client
{
    public partial class MainWindow : Window
    {
        private Peer? _peer;

        public MainWindow()
        {
            InitializeComponent();
            Closing += (_, _) => _peer?.Dispose();
        }

        private async void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            if (!TryGetAddress(out string ip, out int port))
                return;

            var peer = new Peer();
            peer.Connected += () =>
            {
                Log($"Соединение установлено. Сервер: {peer.RemoteAddress}:{peer.Port}");
                UpdateUi(true);
            };
            peer.Disconnected += () =>
            {
                Log("Сервер закрыл соединение (после ответа).");
                UpdateUi(false);
            };
            peer.MessageReceived += message => Log($"Ответ сервера: {message}");
            peer.Error += message => Log($"Ошибка: {message}");

            try
            {
                await peer.ConnectAsync(ip, port);
                _peer = peer;
            }
            catch (Exception ex)
            {
                peer.Dispose();
                Log($"Не удалось подключиться: {ex.Message}");
                MessageBox.Show(this, "Проверьте, что сервер запущен, и повторите попытку.",
                    "Ошибка подключения", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void DisconnectButton_Click(object sender, RoutedEventArgs e)
        {
            Peer? peer = _peer;
            if (peer is null)
                return;

            _peer = null;
            await peer.DisconnectAsync();
            peer.Dispose();

            Log("Вы отключились от сервера.");
            UpdateUi(false);
        }

        private async void TimeButton_Click(object sender, RoutedEventArgs e) =>
            await RequestAsync("time", "время");

        private async void DateButton_Click(object sender, RoutedEventArgs e) =>
            await RequestAsync("date", "дата");

        private async Task RequestAsync(string command, string title)
        {
            Peer? peer = _peer;
            if (peer is null)
            {
                MessageBox.Show(this, "Сначала нажмите «Подключиться».",
                    "Нет соединения", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                if (!peer.IsConnected)
                    await peer.ConnectAsync(IpBox.Text.Trim(), int.Parse(PortBox.Text.Trim()));

                await peer.SendAsync(command);
                Log($"Запрос «{title}» отправлен.");
            }
            catch (Exception ex)
            {
                Log($"Ошибка: {ex.Message}");
            }
        }

        private bool TryGetAddress(out string ip, out int port)
        {
            ip = IpBox.Text.Trim();
            port = 0;

            if (ip.Length == 0)
            {
                MessageBox.Show(this, "Введите IP-адрес сервера.", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            if (!int.TryParse(PortBox.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                MessageBox.Show(this, "Введите корректный номер порта (1–65535).",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            return true;
        }

        private void UpdateUi(bool connected)
        {
            ConnectButton.IsEnabled = !connected;
            DisconnectButton.IsEnabled = connected;
            IpBox.IsEnabled = !connected;
            PortBox.IsEnabled = !connected;
            StatusText.Text = connected ? "Подключено" : "Не подключено";
        }

        private void Log(string text)
        {
            LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
            LogBox.ScrollToEnd();
        }
    }
}
