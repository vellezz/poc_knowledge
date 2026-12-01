using Bff.Experience.Shared.Composition;

// BFF experience mental: experience jest stałą tego hosta (klient nie może jej zmienić), reszta to konfiguracja
// (Auth z własnym odbiorcą mental-bff, Downstream:Materials:BaseAddress). Logika BFF-a jest w Bff.Experience.Shared.
var builder = WebApplication.CreateBuilder(args);
builder.AddExperienceBff(experience: "mental");

var app = builder.Build();
app.UseExperienceBff();
app.Run();

/// <summary>Punkt wejścia hosta (dla testów: <c>WebApplicationFactory</c>).</summary>
public partial class Program;
