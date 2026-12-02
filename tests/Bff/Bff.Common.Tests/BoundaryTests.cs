using System.Reflection;
using Bff.Common.Http;
using Microsoft.AspNetCore.Mvc;

namespace Bff.Common.Tests;

/// <summary>
/// <c>Bff.Common</c> to mała biblioteka techniczna: bez kontrolerów, bez klientów serwisu (interfejsów Refit) i bez
/// referencji do projektów serwisu, EF Core czy MediatR.
/// </summary>
public class BoundaryTests
{
    private static readonly Assembly Common = typeof(ActionResultExtensions).Assembly;

    [Fact]
    public void It_has_no_controllers()
        => Common.GetTypes().Where(t => typeof(ControllerBase).IsAssignableFrom(t)).Should().BeEmpty();

    /// <summary>Klient serwisu to interfejs Refit wygenerowany w projekcie BFF-a — biblioteka nie ma żadnego interfejsu.</summary>
    [Fact]
    public void It_has_no_service_client()
        => Common.GetTypes().Where(t => t.IsInterface).Should().BeEmpty();

    [Fact]
    public void It_references_no_service_and_no_database()
        => Common.GetReferencedAssemblies().Select(a => a.Name!)
            .Where(n => n.StartsWith("Materials.", StringComparison.Ordinal) || n.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                        || n.StartsWith("MediatR", StringComparison.Ordinal))
            .Should().BeEmpty();
}
