using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SiteSearch
{
    public enum CrawlResult
    {
        Completed,
        TimedOut,
        Stopped
    }

    public record SearchMatch(string Url, string Fragment, string Content, DateTime FoundAt);

    public class CrawlOptions
    {
        public string StartUrl { get; init; } = "";
        public string SearchText { get; init; } = "";
        public TimeSpan MaxTime { get; init; } = TimeSpan.FromSeconds(30);
        public int ThreadCount { get; init; } = 4;
        public string LogPath { get; init; } = "search_log.jsonl";
    }

    public class SiteCrawler
    {
        private const int MaxWorkers = 8;

        private readonly CrawlOptions _options;
        private readonly ConcurrentQueue<string> _queue = new();
        private readonly ConcurrentDictionary<string, byte> _visited = new(StringComparer.OrdinalIgnoreCase);
        private readonly SemaphoreSlim _wake = new(0);
        private readonly ManualResetEventSlim _pauseGate = new(true);
        private readonly object _logLock = new();
        private readonly HttpClient _http;

        private CancellationTokenSource? _cts;
        private string _host = "";
        private int _pending;
        private int _targetThreads;
        private int _finished;
        private int _processed;
        private volatile bool _running;
        private volatile bool _manualStop;

        public event Action<SearchMatch>? MatchFound;
        public event Action<string>? StatusChanged;
        public event Action<CrawlResult>? Completed;

        public SiteCrawler(CrawlOptions options)
        {
            _options = options;
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("SiteSearch/1.0 (educational app)");
        }

        public bool IsRunning => _running;

        public void Start()
        {
            if (_running)
            {
                return;
            }

            var startUri = new Uri(_options.StartUrl);
            _host = startUri.Host;
            _queue.Clear();
            _visited.Clear();
            _queue.Enqueue(startUri.AbsoluteUri);
            _visited[startUri.AbsoluteUri] = 0;
            _pending = 1;
            _finished = 0;
            _processed = 0;
            _manualStop = false;
            _targetThreads = Math.Clamp(_options.ThreadCount, 1, MaxWorkers);
            _running = true;
            _pauseGate.Set();

            _cts = new CancellationTokenSource(_options.MaxTime);
            _cts.Token.Register(OnCancelled);

            for (int i = 0; i < MaxWorkers; i++)
            {
                int index = i;
                _ = Task.Run(() => WorkerAsync(index, _cts.Token));
            }

            StatusChanged?.Invoke("Поиск запущен.");
        }

        public void Pause()
        {
            if (!_running)
            {
                return;
            }

            _pauseGate.Reset();
            StatusChanged?.Invoke("Поиск приостановлен.");
        }

        public void Resume()
        {
            if (!_running)
            {
                return;
            }

            _pauseGate.Set();
            StatusChanged?.Invoke("Поиск продолжен.");
        }

        public void Stop()
        {
            if (!_running)
            {
                return;
            }

            _manualStop = true;
            Finish(CrawlResult.Stopped);
        }

        public void SetThreadCount(int count)
        {
            _targetThreads = Math.Clamp(count, 1, MaxWorkers);
            for (int i = 0; i < MaxWorkers; i++)
            {
                _wake.Release();
            }
        }

        private void OnCancelled()
        {
            if (!_manualStop)
            {
                Finish(CrawlResult.TimedOut);
            }
        }

        private void Finish(CrawlResult result)
        {
            if (Interlocked.Exchange(ref _finished, 1) == 1)
            {
                return;
            }

            _running = false;
            _pauseGate.Set();

            if (result != CrawlResult.TimedOut)
            {
                try
                {
                    _cts?.Cancel();
                }
                catch (ObjectDisposedException)
                {
                }
            }

            string message = result switch
            {
                CrawlResult.Completed => "Поиск завершён.",
                CrawlResult.TimedOut => "Время поиска истекло. Результаты сохранены.",
                _ => "Поиск остановлен. Результаты сохранены."
            };

            StatusChanged?.Invoke(message);
            Completed?.Invoke(result);
        }

        private async Task WorkerAsync(int index, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                if (index >= _targetThreads)
                {
                    try
                    {
                        await Task.Delay(100, token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }

                    continue;
                }

                try
                {
                    _pauseGate.Wait(token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (!_queue.TryDequeue(out string? url))
                {
                    if (Volatile.Read(ref _pending) == 0)
                    {
                        break;
                    }

                    try
                    {
                        await _wake.WaitAsync(100, token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }

                    continue;
                }

                try
                {
                    await ProcessPageAsync(url, token);
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception ex)
                {
                    StatusChanged?.Invoke($"Ошибка на {url}: {ex.Message}");
                }
                finally
                {
                    if (Interlocked.Decrement(ref _pending) == 0)
                    {
                        Finish(CrawlResult.Completed);
                    }
                }
            }
        }

        private async Task ProcessPageAsync(string url, CancellationToken token)
        {
            string html = await _http.GetStringAsync(url, token);
            string text = HtmlToText(html);

            if (!string.IsNullOrEmpty(_options.SearchText) &&
                text.Contains(_options.SearchText, StringComparison.OrdinalIgnoreCase))
            {
                var match = new SearchMatch(url, ExtractFragment(text, _options.SearchText), html, DateTime.Now);
                SaveMatch(match);
                MatchFound?.Invoke(match);
            }

            var baseUri = new Uri(url);
            foreach (Match linkMatch in Regex.Matches(html, "href\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase))
            {
                string href = WebUtility.HtmlDecode(linkMatch.Groups[1].Value).Trim();
                if (href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
                    href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
                    href.StartsWith("#"))
                {
                    continue;
                }

                if (!Uri.TryCreate(baseUri, href, out Uri? next) ||
                    (next.Scheme != Uri.UriSchemeHttp && next.Scheme != Uri.UriSchemeHttps) ||
                    !string.Equals(next.Host, _host, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string clean = new UriBuilder(next) { Fragment = "" }.Uri.AbsoluteUri;
                if (_visited.TryAdd(clean, 0))
                {
                    Interlocked.Increment(ref _pending);
                    _queue.Enqueue(clean);
                    _wake.Release();
                }
            }

            int processed = Interlocked.Increment(ref _processed);
            if (processed % 10 == 0)
            {
                StatusChanged?.Invoke($"Обработано страниц: {processed}.");
            }
        }

        private static string HtmlToText(string html)
        {
            string text = Regex.Replace(html, "<script[^>]*>.*?</script>", " ",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "<style[^>]*>.*?</style>", " ",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "<[^>]+>", " ");
            text = WebUtility.HtmlDecode(text);
            text = Regex.Replace(text, "\\s+", " ").Trim();
            return text;
        }

        private static string ExtractFragment(string text, string search)
        {
            int index = text.IndexOf(search, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                return string.Empty;
            }

            int start = Math.Max(0, index - 120);
            int length = Math.Min(text.Length - start, search.Length + 240);
            string fragment = text.Substring(start, length);
            return (start > 0 ? "..." : "") + fragment + (start + length < text.Length ? "..." : "");
        }

        private void SaveMatch(SearchMatch match)
        {
            string line = JsonSerializer.Serialize(match);
            lock (_logLock)
            {
                File.AppendAllText(_options.LogPath, line + Environment.NewLine, Encoding.UTF8);
            }
        }
    }
}
