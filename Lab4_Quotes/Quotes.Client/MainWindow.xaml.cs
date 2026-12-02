using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Quotes.Core;

namespace Quotes.Client
{
    public partial class MainWindow : Window
    {
        private readonly QuoteClient _client = new();
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
        private bool _busy;
        private int _quoteCount;

        public MainWindow()
        {
            InitializeComponent();
            _timer.Tick += Timer_Tick;
            Closing += (_, _) =>
            {
                _timer.Stop();
                _client.Dispose();
            };
        }

        private async void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || _client.IsConnected)
                return;

            string host = HostBox.Text.Trim();
            if (host.Length == 0)
                host = "127.0.0.1";

            if (!int.TryParse(PortBox.Text.Trim(), out int port) || port < 1 || port > 65535)
            {
                MessageBox.Show(this, "Введите корректный порт (1–65535).",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string login = LoginBox.Text.Trim();
            string password = PasswordBox.Password;

            if (login.Length == 0 || password.Length == 0)
            {
                MessageBox.Show(this, "Введите имя пользователя и пароль.",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetBusy(true);

            try
            {
                QuoteConnectResult result = await _client.ConnectAsync(host, port, login, password);

                StatusText.Text = result.Message;
                StatusText.Foreground = result.Status == QuoteConnectStatus.Success
                    ? Brushes.Green
                    : Brushes.Firebrick;

                if (result.Status == QuoteConnectStatus.Success)
                {
                    QuotesList.Items.Clear();
                    _quoteCount = 0;
                    CountText.Text = "Получено цитат: 0";
                }
                else
                {
                    MessageBox.Show(this, result.Message, "Подключение не выполнено",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async void DisconnectButton_Click(object sender, RoutedEventArgs e)
        {
            if (_busy)
                return;

            AutoCheck.IsChecked = false;
            SetBusy(true);

            try
            {
                await _client.DisconnectAsync();
                StatusText.Text = "Соединение закрыто.";
                StatusText.Foreground = Brushes.Gray;
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async void QuoteButton_Click(object sender, RoutedEventArgs e)
        {
            await LoadQuoteAsync();
        }

        private async void Timer_Tick(object? sender, EventArgs e)
        {
            await LoadQuoteAsync();
        }

        private async void AutoCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (AutoCheck.IsChecked == true && _client.IsConnected)
            {
                _timer.Start();
                await LoadQuoteAsync();
            }
            else
            {
                _timer.Stop();
            }
        }

        private async Task LoadQuoteAsync()
        {
            if (_busy || !_client.IsConnected)
                return;

            SetBusy(true);

            try
            {
                QuoteResult result = await _client.GetQuoteAsync();

                if (result.Status == QuoteRequestStatus.Success)
                {
                    AddQuote(result.Message);
                    StatusText.Text = $"Цитата получена. Всего: {_quoteCount}.";
                    StatusText.Foreground = Brushes.Green;
                    return;
                }

                if (result.Status == QuoteRequestStatus.LimitReached)
                    AddInfo("Лимит цитат достигнут. " + result.Message);

                StatusText.Text = result.Message;
                StatusText.Foreground = Brushes.Firebrick;
                AutoCheck.IsChecked = false;
                _timer.Stop();
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void AddQuote(string text)
        {
            _quoteCount++;
            AddInfo(text);
            CountText.Text = $"Получено цитат: {_quoteCount}";
        }

        private void AddInfo(string text)
        {
            string item = $"{DateTime.Now:HH:mm:ss}  {text}";
            int index = QuotesList.Items.Add(item);
            QuotesList.ScrollIntoView(QuotesList.Items[index]);
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            UpdateUi();
        }

        private void UpdateUi()
        {
            bool connected = _client.IsConnected;

            ConnectButton.IsEnabled = !connected && !_busy;
            DisconnectButton.IsEnabled = connected && !_busy;
            QuoteButton.IsEnabled = connected && !_busy;
            AutoCheck.IsEnabled = connected;
            HostBox.IsEnabled = !connected && !_busy;
            PortBox.IsEnabled = !connected && !_busy;
            LoginBox.IsEnabled = !connected && !_busy;
            PasswordBox.IsEnabled = !connected && !_busy;
        }
    }
}
