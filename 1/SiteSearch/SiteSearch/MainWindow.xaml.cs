using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;

namespace SiteSearch
{
    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<SearchMatch> _matches = new();
        private SiteCrawler? _crawler;
        private bool _paused;

        public MainWindow()
        {
            InitializeComponent();
            ResultsList.ItemsSource = _matches;
            UpdateButtons();
        }

        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (_crawler?.IsRunning == true)
            {
                return;
            }

            if (!Uri.TryCreate(UrlBox.Text.Trim(), UriKind.Absolute, out Uri? start) ||
                (start.Scheme != Uri.UriSchemeHttp && start.Scheme != Uri.UriSchemeHttps))
            {
                StatusText.Text = "Укажите корректный http(s)-адрес.";
                return;
            }

            if (string.IsNullOrWhiteSpace(SearchBox.Text))
            {
                StatusText.Text = "Укажите текст для поиска.";
                return;
            }

            if (!int.TryParse(TimeBox.Text.Trim(), out int seconds) || seconds <= 0)
            {
                StatusText.Text = "Максимальное время должно быть положительным числом.";
                return;
            }

            _matches.Clear();
            ContentBox.Clear();
            MatchesText.Text = "Совпадений: 0";
            _paused = false;

            string logPath = Path.Combine(AppContext.BaseDirectory,
                $"search_log_{DateTime.Now:yyyyMMdd_HHmmss}.jsonl");

            var options = new CrawlOptions
            {
                StartUrl = start.AbsoluteUri,
                SearchText = SearchBox.Text.Trim(),
                MaxTime = TimeSpan.FromSeconds(seconds),
                ThreadCount = (int)ThreadSlider.Value,
                LogPath = logPath
            };

            _crawler = new SiteCrawler(options);
            _crawler.MatchFound += OnMatchFound;
            _crawler.StatusChanged += OnStatusChanged;
            _crawler.Completed += OnCompleted;
            _crawler.Start();

            StatusText.Text = "Поиск запущен.";
            Progress.IsIndeterminate = true;
            UpdateButtons();
        }

        private void PauseButton_Click(object sender, RoutedEventArgs e)
        {
            _crawler?.Pause();
            _paused = true;
            UpdateButtons();
        }

        private void ResumeButton_Click(object sender, RoutedEventArgs e)
        {
            _crawler?.Resume();
            _paused = false;
            UpdateButtons();
        }

        private void StopButton_Click(object sender, RoutedEventArgs e)
        {
            _crawler?.Stop();
        }

        private void ThreadSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            _crawler?.SetThreadCount((int)e.NewValue);
        }

        private void OnMatchFound(SearchMatch match)
        {
            Dispatcher.BeginInvoke(() =>
            {
                _matches.Add(match);
                MatchesText.Text = $"Совпадений: {_matches.Count}";
            });
        }

        private void OnStatusChanged(string message)
        {
            Dispatcher.BeginInvoke(() => StatusText.Text = message);
        }

        private void OnCompleted(CrawlResult result)
        {
            Dispatcher.BeginInvoke(() =>
            {
                _paused = false;
                Progress.IsIndeterminate = false;
                UpdateButtons();
            });
        }

        private void ResultsList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (ResultsList.SelectedItem is SearchMatch match)
            {
                ContentBox.Text = match.Content;
            }
        }

        private void UpdateButtons()
        {
            bool running = _crawler?.IsRunning == true;
            StartButton.IsEnabled = !running;
            PauseButton.IsEnabled = running && !_paused;
            ResumeButton.IsEnabled = running && _paused;
            StopButton.IsEnabled = running;
        }

        private void Window_Closing(object? sender, CancelEventArgs e)
        {
            _crawler?.Stop();
        }
    }
}
