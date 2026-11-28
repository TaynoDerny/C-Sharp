using System;
using System.Windows;
using Sockets.Core;

namespace Task2.Server
{
    public partial class MainWindow : Window
    {
        private static readonly string[] Weekdays =
        {
            "воскресенье", "понедельник", "вторник", "среда",
            "четверг", "пятница", "суббота"
        };

        private Peer? _peer;

        public MainWindow()
        {
            InitializeComponent();
            Closing += (_, _) => _peer?.Dispose();
        }

        private async void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (!TryGetPort(out int port))
                return;

            var peer = new Peer();
            peer.Connected += () => Log($"Подключён клиент: {peer.RemoteAddress}");
            peer.Disconnected += () => Log("Соединение закрыто.");
            peer.MessageReceived += message => OnMessageReceived(peer, message);
            peer.Error += message => Log($"Ошибка: {message}");

            try
            {
                await peer.StartServerAsync(port);
                _peer = peer;

                Log($"Сервер запущен. Порт: {peer.Port}");
                Log("Ожидание клиента...");
                StatusText.Text = $"Сервер запущен на порту {peer.Port}";
                StartButton.IsEnabled = false;
                StopButton.IsEnabled = true;
                PortBox.IsEnabled = false;
            }
            catch (Exception ex)
            {
                peer.Dispose();
                Log($"Не удалось запустить сервер: {ex.Message}");
                MessageBox.Show(this, ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void StopButton_Click(object sender, RoutedEventArgs e)
        {
            Peer? peer = _peer;
            if (peer is null)
                return;

            _peer = null;
            await peer.StopAsync();
            peer.Dispose();

            Log("Сервер остановлен.");
            StatusText.Text = "Сервер остановлен";
            StartButton.IsEnabled = true;
            StopButton.IsEnabled = false;
            PortBox.IsEnabled = true;
        }

        private async void OnMessageReceived(Peer peer, string message)
        {
            string request = message.Trim();
            string requestName = request switch
            {
                "time" => "время",
                "date" => "дата",
                _ => request
            };

            Log($"В {DateTime.Now:HH:mm} от {peer.RemoteAddress} получен запрос: {requestName}");

            string reply = request switch
            {
                "time" => "Текущее время на сервере: " + DateTime.Now.ToString("HH:mm:ss"),
                "date" => "Текущая дата на сервере: " + FormatDate(DateTime.Now),
                _ => "Неизвестный запрос: " + message
            };

            try
            {
                await peer.SendAsync(reply);
                Log("Ответ отправлен, соединение закрывается.");

                await peer.DisconnectAsync();
            }
            catch (Exception ex)
            {
                Log($"Ошибка отправки: {ex.Message}");
            }
        }

        private static string FormatDate(DateTime date) =>
            $"{date:dd.MM.yyyy}, {Weekdays[(int)date.DayOfWeek]}";

        private bool TryGetPort(out int port)
        {
            if (int.TryParse(PortBox.Text.Trim(), out port) && port >= 1 && port <= 65535)
                return true;

            MessageBox.Show(this, "Введите корректный номер порта (1–65535).",
                "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        private void Log(string text)
        {
            LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
            LogBox.ScrollToEnd();
        }
    }
}
