using System;
using System.Windows;
using Sockets.Core;

namespace Task1.Client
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
            string ip = IpBox.Text.Trim();

            if (ip.Length == 0)
            {
                MessageBox.Show(this, "Введите IP-адрес сервера.", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!TryGetPort(out int port))
                return;

            var peer = new Peer();
            peer.Connected += () =>
            {
                Log($"Соединение установлено. Сервер: {peer.RemoteAddress}:{peer.Port}");
                UpdateUi(true);
            };
            peer.Disconnected += () =>
            {
                Log("Соединение закрыто.");
                UpdateUi(false);
            };
            peer.MessageReceived += message =>
                Log($"В {DateTime.Now:HH:mm} от {peer.RemoteAddress} получена строка: {message}");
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

        private async void SendButton_Click(object sender, RoutedEventArgs e)
        {
            Peer? peer = _peer;
            if (peer is null || !peer.IsConnected)
                return;

            const string greeting = "Привет, сервер!";

            try
            {
                await peer.SendAsync(greeting);
                Log($"Отправлено серверу: {greeting}");
            }
            catch (Exception ex)
            {
                Log($"Ошибка отправки: {ex.Message}");
            }
        }

        private bool TryGetPort(out int port)
        {
            if (int.TryParse(PortBox.Text.Trim(), out port) && port >= 1 && port <= 65535)
                return true;

            MessageBox.Show(this, "Введите корректный номер порта (1–65535).",
                "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        private void UpdateUi(bool connected)
        {
            ConnectButton.IsEnabled = !connected;
            DisconnectButton.IsEnabled = connected;
            SendButton.IsEnabled = connected;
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
