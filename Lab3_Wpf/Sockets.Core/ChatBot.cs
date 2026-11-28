namespace Sockets.Core;

public sealed class ChatBot
{
    private static readonly string[] Phrases =
    {
        "Привет! Как твои дела?",
        "Интересно, расскажи подробнее.",
        "Я тебя понял.",
        "А что ты об этом думаешь?",
        "Согласен, звучит логично.",
        "Хорошая мысль!",
        "Не уверен, но давай попробуем.",
        "Продолжай, я слушаю.",
        "Любопытно, а что было дальше?",
        "Давай обсудим это позже."
    };

    private readonly Random _random = new();

    public string NextPhrase() => Phrases[_random.Next(Phrases.Length)];

    public bool IsBotPhrase(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return false;

        string value = message.Trim();
        return Phrases.Any(phrase => string.Equals(phrase, value, StringComparison.OrdinalIgnoreCase));
    }
}
