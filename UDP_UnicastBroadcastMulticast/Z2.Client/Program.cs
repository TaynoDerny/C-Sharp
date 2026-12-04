using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

// Задание 2. Поиск сервера через Broadcast: клиент-искатель (Client.exe).
using var udp = new UdpClient(); // создаём UdpClient без привязки к конкретному адресу
udp.EnableBroadcast = true; // КРИТИЧЕСКИ ВАЖНО: явно разрешаем отправку broadcast-пакетов; без этой строки будет SocketException!
udp.Client.ReceiveTimeout = 3000; // ждём ответ не дольше 3 секунд; таймаут → SocketException (это нормально)

var broadcast = new IPEndPoint(IPAddress.Broadcast, 7100); // IPAddress.Broadcast == 255.255.255.255; порт 7100; клиент не знает IP сервера
byte[] query = Encoding.UTF8.GetBytes("ГДЕ_СЕРВЕР?"); // текст запроса
udp.Send(query, query.Length, broadcast); // BROADCAST-рассылка всей локальной сети (не выходит в интернет); отправитель группе не вступает

int found = 0;

while (true) // собираем ВСЕ ответы за 3 секунды (может быть несколько серверов)
{
    try
    {
        IPEndPoint from = new IPEndPoint(IPAddress.Any, 0); // сюда попадёт адрес ответившего сервера
        byte[] resp = udp.Receive(ref from); // ждём ответ; по истечении ReceiveTimeout бросится SocketException

        if (Encoding.UTF8.GetString(resp) == "Я_СЕРВЕР")
        {
            Console.WriteLine($"Найден сервер по адресу {from.Address}!"); // ответ пришёл лично (unicast) от конкретного сервера
            found++;
        }
    }
    catch (SocketException) // таймаут истёк — выходим из цикла
    {
        break;
    }
}

if (found == 0)
    Console.WriteLine("Сервер не найден."); // никто не ответил за 3 секунды
