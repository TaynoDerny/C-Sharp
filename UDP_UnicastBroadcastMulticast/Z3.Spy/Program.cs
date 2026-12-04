using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

// Задание 3. Групповая рассылка на Multicast: «посторонний» (Spy.exe).
using var udp = new UdpClient();

// разрешаем повторное использование адреса, как у получателя
udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);

// Bind к тому же порту 7200 (иначе не увидит даже попыток доставки)
udp.Client.Bind(new IPEndPoint(IPAddress.Any, 7200));

// НЕ вызываем JoinMulticastGroup! Без вступления в группу multicast-пакеты НЕ приходят (в отличие от broadcast).
Console.WriteLine("Ожидаю..."); // правильный результат: ничего не приходит, здесь только "Ожидаю..."

while (true)
{
    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
    byte[] data = udp.Receive(ref remote); // не должно срабатывать: не подписчик группы
    Console.WriteLine(Encoding.UTF8.GetString(data));
}
