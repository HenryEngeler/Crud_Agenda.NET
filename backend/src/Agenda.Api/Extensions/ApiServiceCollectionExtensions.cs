using Agenda.Api.Auth;
using Agenda.Api.Errors;
using Agenda.Application.Abstractions;
using Agenda.Infrastructure.Persistence;
using Agenda.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace Agenda.Api.Extensions;

public static class ApiServiceCollectionExtensions
{
    public const string CorsPolicy = "web";

    /// <summary>Serviços próprios da camada HTTP: controllers, erros, autenticação, CORS e health check.</summary>
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers(options =>
                // Erros de binding usam o nome JSON (camelCase), igual aos erros de validação.
                options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider()))
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
            {
                var problem = new ValidationProblemDetails(context.ModelState)
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Dados inválidos.",
                };
                return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
            });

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
                bearer.Events = new JwtBearerEvents { OnChallenge = WriteUnauthorizedProblemAsync };
            });
        services.AddAuthorization();

        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:5173"];
        services.AddCors(options => options.AddPolicy(CorsPolicy, policy => policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()));

        services.AddHealthChecks().AddDbContextCheck<AgendaDbContext>("postgres");

        services.AddSwagger();

        return services;
    }

    private static void AddSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Agenda de Contatos API",
                Version = "v1",
                Description = "CRUD de contatos (nome, e-mail e telefone) com autenticação JWT. " +
                              "Cadastre-se em /api/auth/register, copie o accessToken e use o botão Authorize.",
            });

            var xml = Path.Combine(AppContext.BaseDirectory, $"{typeof(ApiServiceCollectionExtensions).Assembly.GetName().Name}.xml");
            options.IncludeXmlComments(xml);

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Cole apenas o token (sem o prefixo 'Bearer').",
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
            });
        });
    }

    /// <summary>Token ausente, expirado ou inválido → 401 em ProblemDetails (em vez de corpo vazio).</summary>
    private static async Task WriteUnauthorizedProblemAsync(JwtBearerChallengeContext context)
    {
        context.HandleResponse();
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        var problemDetails = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context.HttpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Não autenticado.",
                Detail = "Sessão inválida ou expirada.",
            },
        });
    }
}
