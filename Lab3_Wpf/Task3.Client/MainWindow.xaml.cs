using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Sockets.Core;

namespace Task3.Client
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

        private async void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            if (!TryGetAddress(out string ip, out int port))
                return;

            var peer = new Peer();
            peer.Connected += () =>
            {
                _botPolicy.Reset();
                Log($"Соединение установлено. Сервер: {peer.RemoteAddress}:{peer.Port}");
                UpdateUi();

                if (IsComputerMode)
                    _ = StartBotConversationAsync(peer);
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
                await peer.ConnectAsync(ip, port);
                _peer = peer;
                UpdateUi();
            }
            catch (Exception ex)
            {
                peer.Dispose();
                Log($"Не удалось подключиться: {ex.Message}");
                MessageBox.Show(this, "Проверьте IP-адрес и порт, а также что сервер запущен.",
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

        private async Task StartBotConversationAsync(Peer peer)
        {
            try
            {
                await Task.Delay(800);

                if (!peer.IsConnected || !IsComputerMode)
                    return;

                string phrase = _botPolicy.NextReply();
                await peer.SendAsync(phrase);
                Log($"Компьютер: {phrase}");
            }
            catch (Exception ex)
            {
                Log($"Ошибка отправки: {ex.Message}");
            }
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

            if (IsComputerMode && _peer is { IsConnected: true })
                _ = StartBotConversationAsync(_peer);
        }

        private void UpdateUi()
        {
            bool connected = _peer?.IsConnected == true;
            bool human = !IsComputerMode;

            ConnectButton.IsEnabled = !connected;
            DisconnectButton.IsEnabled = connected;
            IpBox.IsEnabled = !connected;
            PortBox.IsEnabled = !connected;

            SendButton.IsEnabled = connected && human;
            MessageInput.IsEnabled = connected && human;

            StatusText.Text = connected ? "Подключено" : "Не подключено";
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

        private void Log(string text)
        {
            LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
            LogBox.ScrollToEnd();
        }
    }
}
