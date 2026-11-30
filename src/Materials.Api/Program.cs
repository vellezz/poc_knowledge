using Materials.Activity;
using Materials.Api.Auth;
using Materials.Catalog;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMaterialsAuth();

builder.Services.AddDbContext<CatalogDbContext>((sp, options) =>
    CatalogDbContext.Configure(options, ConnectionString(sp)));
builder.Services.AddDbContext<ActivityDbContext>((sp, options) =>
    ActivityDbContext.Configure(options, ConnectionString(sp)));

builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblies(
    typeof(CatalogDbContext).Assembly,
    typeof(ActivityDbContext).Assembly,
    typeof(Program).Assembly));

builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();

app.Run();

static string ConnectionString(IServiceProvider sp)
    => sp.GetRequiredService<IConfiguration>().GetConnectionString("Materials")
       ?? throw new InvalidOperationException("Brak ConnectionStrings:Materials.");

public partial class Program;
