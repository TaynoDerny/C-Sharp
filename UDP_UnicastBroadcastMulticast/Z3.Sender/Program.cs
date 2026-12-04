using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

// Задание 3. Групповая рассылка на Multicast: отправитель (Sender.exe).
using var udp = new UdpClient(); // создаём UdpClient; привязка к порту отправителю НЕ нужна
var group = IPAddress.Parse("239.1.1.1"); // групповой адрес из диапазона 239.0.0.0 – 239.255.255.255
int port = 7200;
var endpoint = new IPEndPoint(group, port); // пакет отправляется на групповой адрес + порт

// (опционально) TTL=1 — пакет не покинет локальную сеть; увеличить для маршрутизации
udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);

// ВАЖНО: в группу НЕ вступаем (JoinMulticastGroup отправителю не нужен) — он просто шлёт пакеты на групповой адрес
int n = 1;
while (true) // работаем в цикле
{
    string msg = $"Привет группе! Сообщение №{n}";
    byte[] data = Encoding.UTF8.GetBytes(msg); // кодируем текст
    udp.Send(data, data.Length, endpoint); // MULTICAST: один пакет, доставит сеть только подписчикам группы
    Console.WriteLine(msg); // выводим каждое отправленное сообщение
    n++;
    Thread.Sleep(2000); // каждые 2 секунды
}
