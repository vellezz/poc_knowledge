namespace Materials.Infrastructure.Features.Common;

/// <summary>Unlike the Polish collation of the database, it also finds "nałóg" by "nalog".</summary>
internal static class SearchCollation
{
    public const string Name = "Latin1_General_100_CI_AI";
}
