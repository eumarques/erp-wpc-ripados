using System.Net;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using WpcErp.Api.Erros;
using WpcErp.Api.Seguranca;
using WpcErp.Application;
using WpcErp.Infrastructure;
using WpcErp.Infrastructure.Identidade;
using WpcErp.Infrastructure.Persistencia;

var builder = WebApplication.CreateBuilder(args);

// Atrás do proxy (nginx), o IP real e o esquema HTTPS vêm dos cabeçalhos X-Forwarded-*.
// Só redes privadas (rede interna do Docker) são confiáveis como proxy.
var atrasDeProxy = builder.Configuration.GetValue("Proxy:Ativo", false);
if (atrasDeProxy)
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
        foreach (var rede in new[] { "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16" })
            o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(rede));
        o.ForwardLimit = 1;
    });

// Chaves que protegem cookies e tokens antiforgery: persistidas para sobreviver a reinícios do contêiner.
if (builder.Configuration["DataProtection:Diretorio"] is { Length: > 0 } dirChaves)
    builder.Services.AddDataProtection().SetApplicationName("WpcErp").PersistKeysToFileSystem(new DirectoryInfo(dirChaves));

if (!builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole(o => { o.UseUtcTimestamp = true; o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ "; });
}

builder.Services.AddInfraestrutura(builder.Configuration);
builder.Services.AddAplicacao();
builder.Services.AddSeguranca(builder.Configuration, builder.Environment);
builder.Services.AddControllers(o =>
        o.Filters.Add<ValidarAntiforgeryFiltro>()) // CSRF em todo POST/PUT/DELETE
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<WpcErp.Api.Controllers.ConsultaCep>(c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Cep:Url"] ?? "https://viacep.com.br/");
    c.Timeout = TimeSpan.FromSeconds(5);
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorExcecoes>();
builder.Services.AddOpenApi();

var app = builder.Build();

// "dotnet WpcErp.Api.dll --migrar": aplica migrations + seed e encerra (usado no deploy, antes de subir a API).
if (args.Contains("--migrar"))
{
    using (var scope = app.Services.CreateScope())
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    await SeedIdentidade.ExecutarAsync(app.Services, app.Configuration);
    app.Logger.LogInformation("Migrations e seed aplicados.");
    return;
}

if (atrasDeProxy) app.UseForwardedHeaders();
app.UseCabecalhosSeguranca();
// Erros não tratados viram ProblemDetails sem stack trace.
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}
else
{
    app.UseHsts();
}

await SeedIdentidade.ExecutarAsync(app.Services, app.Configuration);

// Com proxy, o HTTPS termina no nginx (que já redireciona HTTP → HTTPS).
if (!atrasDeProxy) app.UseHttpsRedirection();
app.UseAuthentication();
app.UseRateLimiter();
app.UseTokenXsrf(app.Environment);
app.UseAuthorization();
app.MapControllers();

app.MapGet("/api/saude", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { status = "ok" })
        : Results.Problem("Banco de dados indisponível", statusCode: StatusCodes.Status503ServiceUnavailable))
    .AllowAnonymous()
    .DisableRateLimiting();

app.Run();

public partial class Program;
