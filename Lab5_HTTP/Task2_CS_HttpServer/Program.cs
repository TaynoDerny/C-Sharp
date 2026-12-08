using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

class Program
{
    private const int Port = 8080;

    static async Task Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        var listener = new TcpListener(IPAddress.Loopback, Port);
        listener.Start();
        Console.WriteLine($"HTTP server: http://localhost:{Port}");
        Console.WriteLine("Press Ctrl+C to stop.");

        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync();
            await HandleClientAsync(client);
        }
    }

    private static async Task HandleClientAsync(TcpClient client)
    {
        try
        {
            using var stream = client.GetStream();

            var requestBuilder = new StringBuilder();
            var buffer = new byte[4096];

            while (!requestBuilder.ToString().Contains("\r\n\r\n"))
            {
                int bytesRead = await stream.ReadAsync(buffer);
                if (bytesRead == 0) break;
                requestBuilder.Append(Encoding.ASCII.GetString(buffer, 0, bytesRead));
            }

            string requestLine = requestBuilder.ToString().Split("\r\n")[0];
            string[] parts = requestLine.Split(' ');

            string method = parts.Length > 0 ? parts[0] : string.Empty;
            string path = parts.Length > 1 ? parts[1] : "/";

            int queryIndex = path.IndexOf('?');
            if (queryIndex >= 0) path = path[..queryIndex];

            string status;
            string body;

            if (method == "GET" && path == "/hello")
            {
                status = "HTTP/1.1 200 OK\r\n";
                body = "Hello, HTTP!";
            }
            else
            {
                status = "HTTP/1.1 404 Not Found\r\n";
                body = "Not Found";
            }

            byte[] bodyBytes = Encoding.UTF8.GetBytes(body);

            string headers =
                status +
                "Content-Type: text/plain; charset=utf-8\r\n" +
                $"Content-Length: {bodyBytes.Length}\r\n" +
                "Connection: close\r\n" +
                "\r\n";

            await stream.WriteAsync(Encoding.ASCII.GetBytes(headers));
            await stream.WriteAsync(bodyBytes);
            await stream.FlushAsync();
        }
        catch (IOException)
        {
        }
        finally
        {
            client.Close();
        }
    }
}
