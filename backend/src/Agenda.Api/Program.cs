using Agenda.Api.Extensions;
using Agenda.Application;
using Agenda.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddApiServices(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

// Swagger habilitado em todos os ambientes para facilitar a avaliação (inclusive no Docker).
app.UseSwagger();
app.UseSwaggerUI(options => options.DocumentTitle = "Agenda de Contatos API");

app.UseCors(ApiServiceCollectionExtensions.CorsPolicy);
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

await app.ApplyMigrationsAsync();
await app.RunAsync();

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
