using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

// Задание 1. UDP-эхо на Unicast: отправитель (Sender.exe).
using var udp = new UdpClient(); // создаём UdpClient без привязки; локальный порт выберется автоматически
udp.Client.ReceiveTimeout = 5000; // таймаут приёма 5000 мс, чтобы не зависнуть навсегда, если ответа нет

var remote = new IPEndPoint(IPAddress.Parse("127.0.0.1"), 7000); // адрес получателя: 127.0.0.1, порт 7000 (unicast — конкретный IP и порт); можно указать IP другого компьютера

byte[] sendBytes = Encoding.UTF8.GetBytes("Привет!"); // кодируем текст в байты UTF-8
udp.Send(sendBytes, sendBytes.Length, remote); // отправляем одну датаграмму получателю; соединение не требуется

IPEndPoint from = new IPEndPoint(IPAddress.Any, 0); // сюда попадёт адрес ответившего
byte[] answer = udp.Receive(ref from); // ждём ответ от получателя (с таймаутом); ref from заполняется отправителем ответа
Console.WriteLine("Ответ сервера: " + Encoding.UTF8.GetString(answer)); // выводим ответ в консоль
