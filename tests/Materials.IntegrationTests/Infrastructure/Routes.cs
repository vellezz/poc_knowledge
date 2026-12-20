namespace Materials.IntegrationTests.Infrastructure;

public static class Routes
{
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

    public static class Editorial
    {
        public const string Root = "/v1/editorial";
        public const string Contents = Root + "/contents";
        public const string Versions = Root + "/versions";

        public static class VersionActions
        {
            public const string Submit = "submit";
            public const string Approve = "approve";
            public const string Reject = "reject";
            public const string Recall = "recall";
            public const string Comment = "comment";
            public const string SendBack = "send_back";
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

    public static class Parameters
    {
        public const string Experience = "experience";
        public const string Language = "language";
    }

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
