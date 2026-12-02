using System.Text.Json.Serialization;
using Bff.Common.Downstream;
using Bff.Common.Hosting;
using Bff.Common.Http;
using Mental.Bff.Clients.Materials;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddBffDefaults();
builder.Services.AddBffOpenApi("Mental BFF", "BFF experience mental: materiały czytelnika i dane użytkownika z serwisu materiałów.");
// BFF niczego nie waliduje — reguły rozstrzyga serwis; ciało bez wymaganego pola się nie wiąże (400), a null jest
// pomijany jak w odpowiedziach czytelnika serwisu.
builder.Services.AddControllers(options => options.ModelValidatorProviders.Clear())
    .AddJsonOptions(options => options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)
    .RejectBodiesWithoutRequiredMembers();
builder.Services.AddDownstreamApi<IMaterialsApi>(builder.Configuration, "Materials").AddUserTokenForwarding();

var app = builder.Build();
app.UseBffDefaults();
app.Run();

/// <summary>Punkt wejścia hosta (dla testów: <c>WebApplicationFactory</c>).</summary>
public partial class Program;
