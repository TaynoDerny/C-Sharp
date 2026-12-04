using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

// Задание 3. Групповая рассылка на Multicast: получатель-подписчик (Subscriber.exe).
using var udp = new UdpClient();
var group = IPAddress.Parse("239.1.1.1"); // групповой адрес

// разрешаем повторное использование адреса: несколько получателей на одном компьютере на одном порту
udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);

// ПОРЯДОК ВАЖЕН: СНАЧАЛА Bind к порту 7200...
udp.Client.Bind(new IPEndPoint(IPAddress.Any, 7200));

// ...ЗАТЕМ вступаем в группу. КРИТИЧЕСКИЙ ШАГ: без JoinMulticastGroup ОС не передаст приложению пакеты этой группы
udp.JoinMulticastGroup(group);

Console.WriteLine("Ожидаю..."); // участник группы

try
{
    while (true)
    {
        IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0); // адрес отправителя
        byte[] data = udp.Receive(ref remote); // принимаем multicast-датаграмму
        Console.WriteLine($"[Multicast] {Encoding.UTF8.GetString(data)}"); // выводим сообщение
    }
}
finally
{
    // при завершении работы (в т.ч. Ctrl+C) корректно покидаем группу
    udp.DropMulticastGroup(group);
}
