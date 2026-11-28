namespace Sockets.Core;

public sealed class BotPolicy
{
    private readonly ChatBot _bot = new();
    private int _computerStreak;

    public int MaxComputerExchanges { get; init; } = 6;

    public void Reset() => _computerStreak = 0;

    public void Observe(string incomingMessage)
    {
        _computerStreak = _bot.IsBotPhrase(incomingMessage) ? _computerStreak + 1 : 0;
    }

    public string NextReply() =>
        _computerStreak >= MaxComputerExchanges ? "Пока" : _bot.NextPhrase();
}
