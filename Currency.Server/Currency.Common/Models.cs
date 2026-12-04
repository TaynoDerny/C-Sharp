namespace Currency.Common;

public record RateRequest(string From, string To);
public record RateResponse(string Pair, decimal Rate);
public record AuthRequest(string Username, string Password);