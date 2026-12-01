namespace Bff.Tests.Infrastructure;

/// <summary>Publiczne ścieżki BFF-a experience: <c>/v1/materials/…</c> odwzorowuje <c>/v1/catalog/…</c> i <c>/v1/me/…</c> serwisu.</summary>
public static class BffRoutes
{
    public const string Root = "/v1/materials";
    public const string Contents = Root + "/contents";
    public const string ContentsBatch = Contents + "/batch";
    public const string Courses = Root + "/courses";
    public const string Sync = Root + "/sync";
    public const string References = Root + "/references";
    public const string Search = Root + "/search";
    public const string Suggest = Search + "/suggest";

    public const string Me = Root + "/me";
    public const string Favorites = Me + "/favorites";
    public const string History = Me + "/history";
    public const string Continue = Me + "/continue";
    public const string MeContents = Me + "/contents";
    public const string MeCourses = Me + "/courses";
    public const string Events = Me + "/events";
}
