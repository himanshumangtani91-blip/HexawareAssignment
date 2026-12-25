using CountryDocumentSubmission.Api.Security;
using Microsoft.OpenApi;

namespace CountryDocumentSubmission.Api.Extensions;

/// <summary>
/// Extension methods that register OpenAPI generation and Swagger UI using settings from <c>appsettings.json</c>.
/// </summary>
public static class SwaggerExtensions
{
    public static IServiceCollection AddSwaggerDocumentation(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var authHeaderName = configuration["Authentication:UserIdHeaderName"]
            ?? DevHeaderAuthenticationHandler.UserIdHeaderName;
        var title = configuration["OpenApi:Title"] ?? "Country Document Submission API";
        var version = configuration["OpenApi:Version"] ?? "v1";
        var description = configuration["OpenApi:Description"]
            ?? $"Authenticate locally using a seeded user ID in the {authHeaderName} header.";

        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = title,
                    Version = version,
                    Description = description
                };

                const string schemeId = DevHeaderAuthenticationHandler.SchemeName;
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[schemeId] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    Name = authHeaderName,
                    In = ParameterLocation.Header,
                    Description = description
                };
                document.Security ??= [];
                document.Security.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(schemeId, document)] = []
                });

                return Task.CompletedTask;
            });
        });

        return services;
    }

    public static WebApplication UseSwaggerDocumentation(
        this WebApplication app,
        IConfiguration configuration)
    {
        var title = configuration["OpenApi:Title"] ?? "Country Document Submission API";
        var version = configuration["OpenApi:Version"] ?? "v1";
        var endpointUrl = configuration["OpenApi:EndpointUrl"] ?? "/openapi/v1.json";
        var routePrefix = configuration["OpenApi:RoutePrefix"] ?? "swagger";

        app.MapOpenApi();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint(endpointUrl, $"{title} {version}");
            options.RoutePrefix = routePrefix;
            options.DisplayRequestDuration();
        });

        return app;
    }
}
