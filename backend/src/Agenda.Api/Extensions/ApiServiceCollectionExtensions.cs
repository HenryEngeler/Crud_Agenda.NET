using Agenda.Api.Auth;
using Agenda.Api.Errors;
using Agenda.Application.Abstractions;
using Agenda.Infrastructure.Persistence;
using Agenda.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.Options;

namespace Agenda.Api.Extensions;

public static class ApiServiceCollectionExtensions
{
    public const string CorsPolicy = "web";

    /// <summary>Serviços próprios da camada HTTP: controllers, erros, autenticação, CORS e health check.</summary>
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers(options =>
            // Erros de binding usam o nome JSON (camelCase), igual aos erros de validação.
            options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider()));

        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false; // mantém "sub" como está no token
                bearer.TokenValidationParameters = JwtTokenService.CreateValidationParameters(jwt.Value);
            });
        services.AddAuthorization();

        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:5173"];
        services.AddCors(options => options.AddPolicy(CorsPolicy, policy => policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()));

        services.AddHealthChecks().AddDbContextCheck<AgendaDbContext>("postgres");

        return services;
    }
}
