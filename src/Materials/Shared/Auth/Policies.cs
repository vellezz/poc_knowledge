namespace Materials.Shared.Auth;

/// <summary>Nazwy polityk autoryzacji oraz wartości claimów (decyzje D4 i D5).</summary>
public static class Policies
{
    public const string Reader = "materials.reader";
    public const string Author = "materials.author";
    public const string Reviewer = "materials.reviewer";
    public const string Editor = "materials.editor";
    public const string Operator = "materials.operator";
    public const string Internal = "materials.internal";

    /// <summary>Odczyt panelu (<c>GET /admin/…</c>): każda rola panelu, także recenzent.</summary>
    public const string AdminRead = "materials.admin.read";

    public static class Claims
    {
        public const string Subject = "sub";
        public const string Experience = "experience";
        public const string Role = "role";
        public const string Scope = "scope";
    }

    public static class Roles
    {
        public const string Author = "author";
        public const string Reviewer = "reviewer";
        public const string Editor = "editor";
        public const string Operator = "operator";
    }

    public const string InternalScope = "materials.internal";
}
