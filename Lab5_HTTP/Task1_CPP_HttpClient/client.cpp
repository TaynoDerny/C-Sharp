#include <cctype>
#include <iostream>
#include <string>

#ifdef _WIN32
#include <winsock2.h>
#include <ws2tcpip.h>
#include <windows.h>
#pragma comment(lib, "Ws2_32.lib")
using Socket = SOCKET;
constexpr Socket kInvalidSocket = INVALID_SOCKET;
#else
#include <sys/types.h>
#include <sys/socket.h>
#include <netdb.h>
#include <unistd.h>
using Socket = int;
constexpr Socket kInvalidSocket = -1;
#endif

namespace {

void CloseSocket(Socket sock)
{
#ifdef _WIN32
    closesocket(sock);
#else
    close(sock);
#endif
}

bool SendAll(Socket sock, const std::string& data)
{
    std::size_t sent = 0;
    while (sent < data.size()) {
        int n = static_cast<int>(send(sock, data.data() + sent,
                                      static_cast<int>(data.size() - sent), 0));
        if (n <= 0) return false;
        sent += static_cast<std::size_t>(n);
    }
    return true;
}

void PrintSection(const char* title, const std::string& text)
{
    std::cout << "=== " << title << " ===\n";
    std::cout << text;
    if (!text.empty() && text.back() != '\n') std::cout << '\n';
    std::cout << '\n';
}

bool IsChunked(const std::string& headers)
{
    std::string lower = headers;
    for (char& ch : lower) ch = static_cast<char>(std::tolower(static_cast<unsigned char>(ch)));
    return lower.find("transfer-encoding: chunked") != std::string::npos;
}

std::string DecodeChunked(const std::string& data)
{
    std::string result;
    std::size_t pos = 0;

    while (pos < data.size()) {
        const std::size_t lineEnd = data.find("\r\n", pos);
        if (lineEnd == std::string::npos) break;

        std::string sizeText = data.substr(pos, lineEnd - pos);
        const std::size_t semicolon = sizeText.find(';');
        if (semicolon != std::string::npos) sizeText.erase(semicolon);

        std::size_t begin = sizeText.find_first_not_of(" \t");
        std::size_t end = sizeText.find_last_not_of(" \t");
        if (begin == std::string::npos || end == std::string::npos) break;
        sizeText = sizeText.substr(begin, end - begin + 1);

        std::size_t blockSize = 0;
        try {
            blockSize = static_cast<std::size_t>(std::stoull(sizeText, nullptr, 16));
        }
        catch (...) {
            break;
        }

        pos = lineEnd + 2;
        if (blockSize == 0) break;
        if (pos + blockSize > data.size()) blockSize = data.size() - pos;

        result.append(data, pos, blockSize);
        pos += blockSize;
        if (data.compare(pos, 2, "\r\n") == 0) pos += 2;
    }

    return result;
}

}

int main()
{
#ifdef _WIN32
    SetConsoleOutputCP(CP_UTF8);

    WSADATA wsaData;
    if (WSAStartup(MAKEWORD(2, 2), &wsaData) != 0) {
        std::cerr << "WSAStartup failed\n";
        return 1;
    }
#endif

    const char* host = "example.com";
    const char* port = "80";

    addrinfo hints{};
    hints.ai_family = AF_UNSPEC;
    hints.ai_socktype = SOCK_STREAM;

    addrinfo* res = nullptr;
    if (getaddrinfo(host, port, &hints, &res) != 0) {
        std::cerr << "getaddrinfo failed\n";
#ifdef _WIN32
        WSACleanup();
#endif
        return 1;
    }

    Socket sock = kInvalidSocket;
    for (addrinfo* p = res; p != nullptr; p = p->ai_next) {
        sock = socket(p->ai_family, p->ai_socktype, p->ai_protocol);
        if (sock == kInvalidSocket) continue;
        if (connect(sock, p->ai_addr, static_cast<int>(p->ai_addrlen)) == 0) break;
        CloseSocket(sock);
        sock = kInvalidSocket;
    }
    freeaddrinfo(res);

    if (sock == kInvalidSocket) {
        std::cerr << "connect failed\n";
#ifdef _WIN32
        WSACleanup();
#endif
        return 1;
    }

    const std::string request =
        "GET / HTTP/1.1\r\n"
        "Host: example.com\r\n"
        "Connection: close\r\n"
        "\r\n";

    if (!SendAll(sock, request)) {
        std::cerr << "send failed\n";
        CloseSocket(sock);
#ifdef _WIN32
        WSACleanup();
#endif
        return 1;
    }

    std::string response;
    char buf[4096];

    for (;;) {
        int n = static_cast<int>(recv(sock, buf, static_cast<int>(sizeof(buf)), 0));
        if (n == 0) break;
        if (n < 0) {
            std::cerr << "recv failed\n";
            CloseSocket(sock);
#ifdef _WIN32
            WSACleanup();
#endif
            return 1;
        }
        response.append(buf, static_cast<std::size_t>(n));
    }

    CloseSocket(sock);
#ifdef _WIN32
    WSACleanup();
#endif

    const std::string delimiter = "\r\n\r\n";
    const std::size_t headerEnd = response.find(delimiter);
    if (headerEnd == std::string::npos) {
        std::cerr << "invalid HTTP response: header delimiter not found\n";
        return 1;
    }

    const std::string head = response.substr(0, headerEnd);
    const std::string statusEndMarker = "\r\n";
    const std::size_t statusEnd = head.find(statusEndMarker);
    const std::string statusLine = head.substr(0, statusEnd);
    const std::string headers = (statusEnd == std::string::npos)
        ? std::string()
        : head.substr(statusEnd + statusEndMarker.size());

    std::string body = response.substr(headerEnd + delimiter.size());
    if (IsChunked(headers)) body = DecodeChunked(body);

    PrintSection("Статус-строка", statusLine);
    PrintSection("Заголовки", headers);
    PrintSection("Тело ответа", body);

    return 0;
}
