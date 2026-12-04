using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

// Задание 2. Поиск сервера через Broadcast: сервер-ответчик (Server.exe).
using var udp = new UdpClient(7100); // создаём UdpClient и привязываемся к UDP-порту 7100
Console.WriteLine("Сервер-ответчик слушает порт 7100..."); // (серверу включать broadcast НЕ нужно)

while (true) // бесконечный цикл; выход через Ctrl+C
{
    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0); // сюда попадёт адрес отправителя
    byte[] data = udp.Receive(ref remote); // принимаем датаграмму; remote заполняется адресом отправителя
    string msg = Encoding.UTF8.GetString(data); // декодируем текст

    if (msg == "ГДЕ_СЕРВЕР?") // реагируем только на наш запрос
    {
        Console.WriteLine($"Получен запрос от {remote}."); // "Получен запрос от <IP:порт>."

        byte[] resp = Encoding.UTF8.GetBytes("Я_СЕРВЕР"); // ответное сообщение
        udp.Send(resp, resp.Length, remote); // ЛИЧНЫЙ (unicast!) ответ именно этому отправителю, несмотря на broadcast-запрос
    }
}
