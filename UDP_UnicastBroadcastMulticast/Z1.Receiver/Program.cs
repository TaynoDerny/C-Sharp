using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

// Задание 1. UDP-эхо на Unicast: получатель (Receiver.exe).
using var udp = new UdpClient(7000); // создаём UdpClient и сразу привязываем его к локальному порту 7000
Console.WriteLine("Сервер слушает порт 7000...");

IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0); // сюда попадёт адрес отправителя (IP + порт); IPAddress.Any слушать на всех интерфейсах
byte[] data = udp.Receive(ref remote); // блокирующий приём ОДНОЙ датаграммы; ref remote заполняется адресом отправителя

string message = Encoding.UTF8.GetString(data); // декодируем байты в строку UTF-8
Console.WriteLine($"Получено от {remote} → {message}"); // выводим отправителя и текст

byte[] response = Encoding.UTF8.GetBytes("Сообщение получено."); // готовим ответ в байты
udp.Send(response, response.Length, remote); // отправляем ответ обратно отправителю (unicast в обратную сторону)
