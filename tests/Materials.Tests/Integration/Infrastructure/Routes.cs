namespace Materials.Tests.Integration.Infrastructure;

/// <summary>
/// Ścieżki API serwisu w jednym miejscu: testy budują adresy od tych zasobów (podścieżki i parametry dopisują same).
/// Stałe, żeby nadawały się do atrybutów <c>InlineData</c>.
/// </summary>
public static class Routes
{
    /// <summary>Odczyty czytelnika (<c>/v1/catalog</c>).</summary>
    public static class Catalog
    {
        public const string Root = "/v1/catalog";
        public const string Contents = Root + "/contents";
        public const string ContentsBatch = Contents + "/batch";
        public const string Courses = Root + "/courses";
        public const string Sync = Root + "/sync";
        public const string References = Root + "/references";
        public const string Search = Root + "/search";
        public const string Suggest = Search + "/suggest";
    }

    /// <summary>Redakcja (<c>/v1/editorial</c>).</summary>
    public static class Editorial
    {
        public const string Root = "/v1/editorial";
        public const string Contents = Root + "/contents";
        public const string Versions = Root + "/versions";

        /// <summary>Operacje obiegu wersji materiału: <c>POST {Versions}/{id}/{operacja}</c>.</summary>
        public static class VersionActions
        {
            public const string Submit = "submit";
            public const string Approve = "approve";
            public const string Reject = "reject";
            public const string SendBack = "send-back";
            public const string Publish = "publish";
            public const string Withdraw = "withdraw";
        }

        public const string Courses = Root + "/courses";
        public const string CourseVersions = Root + "/course-versions";
        public const string ReviewDue = Root + "/review-due";
        public const string WhereUsed = Root + "/where-used";
        public const string Reindex = Root + "/search/reindex";
        public const string Tags = Root + "/tags";
        public const string Persons = Root + "/persons";
        public const string Terms = Root + "/terms";
        public const string Experiences = Root + "/experiences";
        public const string Languages = Root + "/languages";
    }

    /// <summary>
    /// Wymagane parametry zapytania czytelnika. Klient testowy dopisuje je z tożsamości (<see cref="ReaderParametersHandler"/>);
    /// test, który sprawdza ich brak albo złą wartość, buduje tożsamość bez nich albo podaje je w adresie sam.
    /// </summary>
    public static class Parameters
    {
        public const string Experience = "experience";
        public const string Language = "language";
    }

    /// <summary>Dane użytkownika (<c>/v1/me</c>).</summary>
    public static class Me
    {
        public const string Root = "/v1/me";
        public const string Events = Root + "/events";
        public const string Favorites = Root + "/favorites";
        public const string History = Root + "/history";
        public const string Continue = Root + "/continue";
        public const string Contents = Root + "/contents";
        public const string Courses = Root + "/courses";
    }
}
