using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using WpcErp.Api.Erros;
using WpcErp.Api.Seguranca;
using WpcErp.Application;
using WpcErp.Infrastructure;
using WpcErp.Infrastructure.Identidade;
using WpcErp.Infrastructure.Persistencia;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfraestrutura(builder.Configuration);
builder.Services.AddAplicacao();
builder.Services.AddSeguranca(builder.Configuration, builder.Environment);
builder.Services.AddControllers(o =>
        o.Filters.Add<ValidarAntiforgeryFiltro>()) // CSRF em todo POST/PUT/DELETE
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorExcecoes>();
builder.Services.AddOpenApi();

var app = builder.Build();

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

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseRateLimiter();
app.UseTokenXsrf(app.Environment);
app.UseAuthorization();
app.MapControllers();

app.MapGet("/api/saude", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { status = "ok" })
        : Results.Problem("Banco de dados indisponível", statusCode: StatusCodes.Status503ServiceUnavailable))
    .AllowAnonymous();

app.Run();

public partial class Program;
