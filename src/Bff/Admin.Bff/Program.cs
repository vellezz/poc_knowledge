using Admin.Bff.Clients.Materials;
using Bff.Common.Downstream;
using Bff.Common.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddBffDefaults();
builder.Services.AddBffOpenApi("Admin BFF", "BFF panelu redakcyjnego: materiały, kursy, wersje, obieg i słowniki serwisu materiałów.");
// BFF niczego nie waliduje — reguły (także brak wymaganych pól: 422 serwisu) rozstrzyga serwis; null zostaje, jak w
// odpowiedziach redakcji serwisu.
builder.Services.AddControllers(options => options.ModelValidatorProviders.Clear());
builder.Services.AddDownstreamApi<IMaterialsApi>(builder.Configuration, "Materials").AddUserTokenForwarding();

var app = builder.Build();
app.UseBffDefaults();
app.Run();

/// <summary>Punkt wejścia hosta (dla testów: <c>WebApplicationFactory</c>).</summary>
public partial class Program;
