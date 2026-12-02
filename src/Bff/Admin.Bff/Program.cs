using Admin.Bff.Clients.Materials;
using Bff.Common.Downstream;
using Bff.Common.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddBffDefaults();
builder.Services.AddBffOpenApi("Admin BFF", "BFF panelu redakcyjnego: materiały, kursy, wersje, obieg i słowniki serwisu materiałów.");
builder.Services.AddControllers(options => options.ModelValidatorProviders.Clear());
builder.Services.AddDownstreamApi<IMaterialsApi>(builder.Configuration, "Materials").AddUserTokenForwarding();

var app = builder.Build();
app.UseBffDefaults();
app.Run();

public partial class Program;
