using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Quotes.Core;

namespace Quotes.Server
{
    public partial class MainWindow : Window
    {
        private readonly QuoteServer _server = new();

        public MainWindow()
        {
            InitializeComponent();
            _server.Log += OnLog;
            _server.ActiveClientsChanged += OnActiveClientsChanged;
            Closing += (_, _) => _server.Dispose();
        }

        private async void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (!TryReadValue(PortBox, 1, 65535, "порт", out int port))
                return;

            if (!TryReadValue(MaxClientsBox, 1, 100, "максимальное количество клиентов", out int maxClients))
                return;

            if (!TryReadValue(MaxQuotesBox, 1, 1000, "лимит цитат на пользователя", out int maxQuotes))
                return;

            var options = new ServerOptions
            {
                Port = port,
                MaxClients = maxClients,
                MaxQuotesPerUser = maxQuotes
            };

            try
            {
                await _server.StartAsync(options);
                SetRunningState(true);
            }
            catch (Exception ex)
            {
                OnLog($"Не удалось запустить сервер: {ex.Message}");
                MessageBox.Show(this, ex.Message, "Ошибка запуска",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void StopButton_Click(object sender, RoutedEventArgs e)
        {
            await _server.StopAsync();
            SetRunningState(false);
        }

        private void OnLog(string message)
        {
            LogBox.AppendText(message + Environment.NewLine);
            LogBox.ScrollToEnd();
        }

        private void OnActiveClientsChanged(int count)
        {
            ClientsText.Text = $"Подключено клиентов: {count}";
        }

        private void SetRunningState(bool running)
        {
            StartButton.IsEnabled = !running;
            StopButton.IsEnabled = running;
            PortBox.IsEnabled = !running;
            MaxClientsBox.IsEnabled = !running;
            MaxQuotesBox.IsEnabled = !running;

            StatusText.Text = running ? $"Сервер работает на порту {_server.Port}" : "Сервер остановлен";
            StatusText.Foreground = running ? Brushes.Green : Brushes.Gray;
        }

        private bool TryReadValue(TextBox box, int min, int max, string name, out int value)
        {
            if (int.TryParse(box.Text.Trim(), out value) && value >= min && value <= max)
                return true;

            MessageBox.Show(this, $"Введите корректное значение ({name}): от {min} до {max}.",
                "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }
}
