using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Sockets.Core;

namespace Task3.Server
{
    public partial class MainWindow : Window
    {
        private readonly BotPolicy _botPolicy = new();
        private Peer? _peer;

        public MainWindow()
        {
            InitializeComponent();
            Closing += (_, _) => _peer?.Dispose();
        }

        private bool IsComputerMode => ModeBox.SelectedIndex == 1;

        private async void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (!TryGetPort(out int port))
                return;

            var peer = new Peer();
            peer.Connected += () =>
            {
                _botPolicy.Reset();
                Log($"Подключён клиент: {peer.RemoteAddress}");
                UpdateUi();
            };
            peer.Disconnected += () =>
            {
                Log("Соединение закрыто.");
                UpdateUi();
            };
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
                UpdateUi();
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
            UpdateUi();
        }

        private async void OnMessageReceived(Peer peer, string message)
        {
            Log($"Собеседник: {message}");

            if (IsFarewell(message))
            {
                Log("Собеседник попрощался — соединение закрыто.");
                await SafeDisconnectAsync(peer);
                return;
            }

            if (!IsComputerMode)
                return;

            _botPolicy.Observe(message);
            await BotReplyAsync(peer);
        }

        private async Task BotReplyAsync(Peer peer)
        {
            try
            {
                await Task.Delay(Random.Shared.Next(700, 1500));

                if (!peer.IsConnected || !IsComputerMode)
                    return;

                string reply = _botPolicy.NextReply();
                await peer.SendAsync(reply);
                Log($"Компьютер: {reply}");

                if (IsFarewell(reply))
                {
                    Log("Компьютер попрощался — соединение закрыто.");
                    await SafeDisconnectAsync(peer);
                }
            }
            catch (Exception ex)
            {
                Log($"Ошибка отправки: {ex.Message}");
            }
        }

        private async void SendButton_Click(object sender, RoutedEventArgs e) =>
            await SendCurrentMessageAsync();

        private void MessageInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && SendButton.IsEnabled)
            {
                e.Handled = true;
                _ = SendCurrentMessageAsync();
            }
        }

        private async Task SendCurrentMessageAsync()
        {
            Peer? peer = _peer;
            string text = MessageInput.Text.Trim();

            if (peer is null || !peer.IsConnected || text.Length == 0)
                return;

            try
            {
                await peer.SendAsync(text);
                Log($"Вы: {text}");
                MessageInput.Clear();

                if (IsFarewell(text))
                {
                    Log("Вы попрощались — соединение закрыто.");
                    await SafeDisconnectAsync(peer);
                }
            }
            catch (Exception ex)
            {
                Log($"Ошибка отправки: {ex.Message}");
            }
        }

        private void ModeBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (!IsLoaded)
                return;

            UpdateUi();
        }

        private void UpdateUi()
        {
            bool connected = _peer?.IsConnected == true;
            bool human = !IsComputerMode;

            SendButton.IsEnabled = connected && human;
            MessageInput.IsEnabled = connected && human;

            StatusText.Text = connected
                ? "Клиент подключён"
                : (_peer?.IsListening == true
                    ? $"Сервер запущен на порту {_peer.Port}"
                    : "Сервер остановлен");
        }

        private static bool IsFarewell(string message) =>
            string.Equals(message.Trim(), "Пока", StringComparison.OrdinalIgnoreCase);

        private static async Task SafeDisconnectAsync(Peer peer)
        {
            try
            {
                await peer.DisconnectAsync();
            }
            catch
            {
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

        private void Log(string text)
        {
            LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
            LogBox.ScrollToEnd();
        }
    }
}
