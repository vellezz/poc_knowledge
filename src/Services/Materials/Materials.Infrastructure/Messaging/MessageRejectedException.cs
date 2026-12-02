namespace Materials.Infrastructure.Messaging;

/// <summary>
/// Konsument nie przyjął wiadomości, bo przypadek użycia zwrócił porażkę. <see cref="Retryable"/> = <c>false</c>
/// (wiadomość wadliwa) — bez ponowień prosto do kolejki <c>_error</c>; <c>true</c> (chwilowa niedostępność) — ponowienia,
/// a po ich wyczerpaniu <c>_error</c>. Komunikat nie zawiera danych osobowych z wiadomości.
/// </summary>
public sealed class MessageRejectedException(string messageType, string code, bool retryable)
    : Exception($"Wiadomość {messageType} odrzucona: {code}.")
{
    public string Code { get; } = code;

    public bool Retryable { get; } = retryable;
}
