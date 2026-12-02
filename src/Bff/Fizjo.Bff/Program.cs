using System.Text.Json.Serialization;
using Bff.Common.Downstream;
using Bff.Common.Hosting;
using Bff.Common.Http;
using Fizjo.Bff.Clients.Materials;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddBffDefaults();
builder.Services.AddBffOpenApi("Fizjo BFF", "BFF experience fizjo: materiały czytelnika i dane użytkownika z serwisu materiałów.");
builder.Services.AddControllers(options => options.ModelValidatorProviders.Clear())
    .AddJsonOptions(options => options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)
    .RejectBodiesWithoutRequiredMembers();
builder.Services.AddDownstreamApi<IMaterialsApi>(builder.Configuration, "Materials").AddUserTokenForwarding();

var app = builder.Build();
app.UseBffDefaults();
app.Run();

public partial class Program;
