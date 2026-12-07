namespace Media.Application.Security;

public interface ICurrentUser
{
    string? Subject { get; }
}
