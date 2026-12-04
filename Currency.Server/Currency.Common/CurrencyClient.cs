using System.Net.Sockets;
using System.Text;

namespace Currency.Common;

public class CurrencyClient : IDisposable
{
    private TcpClient? _client;
    private NetworkStream? _stream;
    private StreamReader? _reader;
    private StreamWriter? _writer;

    public async Task ConnectAsync(string host, int port)
    {
        _client = new TcpClient();
        await _client.ConnectAsync(host, port);
        _stream = _client.GetStream();
        _reader = new StreamReader(_stream, Encoding.UTF8);
        _writer = new StreamWriter(_stream, Encoding.UTF8) { AutoFlush = true };
    }

    public async Task SendAsync(string message)
    {
        if (_writer == null) throw new InvalidOperationException("Not connected");
        await _writer.WriteLineAsync(message);
    }

    public async Task<string?> ReadLineAsync()
    {
        if (_reader == null) return null;
        return await _reader.ReadLineAsync();
    }

    public void Dispose()
    {
        _reader?.Dispose();
        _writer?.Dispose();
        _stream?.Dispose();
        _client?.Close();
    }
}