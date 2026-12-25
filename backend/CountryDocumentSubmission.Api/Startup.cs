using System.Text.Json.Serialization;
using CountryDocumentSubmission.Api.Data;
using CountryDocumentSubmission.Api.Data.Scaffolded;
using CountryDocumentSubmission.Api.Extensions;
using CountryDocumentSubmission.Api.Middleware;
using CountryDocumentSubmission.Api.Security;
using CountryDocumentSubmission.Api.Services;
using CountryDocumentSubmission.Api.Storage;
using Microsoft.EntityFrameworkCore;

namespace CountryDocumentSubmission.Api;

public sealed class Startup(IConfiguration configuration, IWebHostEnvironment environment)
{
    private readonly DatabaseOptions _databaseOptions =
        configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();

    private string CorsPolicyName => configuration["Cors:PolicyName"] ?? "FrontendDev";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddProblemDetails();
        services.AddExceptionHandler<DomainExceptionHandler>();

        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.AddSingleton<IDocumentStorage, LocalFileDocumentStorage>();

        var rawConnectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured in appsettings.json.");

        var connectionString = DatabaseInitializer.ResolveConnectionString(
            rawConnectionString,
            _databaseOptions,
            environment.ContentRootPath);

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString));

        services
            .AddAuthentication(DevHeaderAuthenticationHandler.SchemeName)
            .AddScheme<DevHeaderAuthenticationOptions, DevHeaderAuthenticationHandler>(
                DevHeaderAuthenticationHandler.SchemeName,
                options => configuration.GetSection(DevHeaderAuthenticationOptions.SectionName).Bind(options));

        services.AddAuthorization();

        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options =>
        {
            options.AddPolicy(CorsPolicyName, policy =>
            {
                policy.WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .WithExposedHeaders("Content-Disposition");
            });
        });

        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        services.AddScoped<ISubmissionService, SubmissionService>();
        services.AddScoped<IDirectoryService, DirectoryService>();

        services
            .AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            });

        services.AddSwaggerDocumentation(configuration);
    }

    public async Task ConfigureAsync(WebApplication app)
    {
        if (_databaseOptions.AutoInitialize)
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await DatabaseInitializer.InitializeAsync(db, _databaseOptions);
        }

        app.UseExceptionHandler();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwaggerDocumentation(configuration);
        }
        else
        {
            app.UseHttpsRedirection();
        }

        app.UseCors(CorsPolicyName);
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();
    }
}
