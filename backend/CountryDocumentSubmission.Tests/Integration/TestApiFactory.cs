using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CountryDocumentSubmission.Api;
using CountryDocumentSubmission.Api.Data.Scaffolded;
using CountryDocumentSubmission.Api.Dto;
using CountryDocumentSubmission.Api.Security;
using CountryDocumentSubmission.Api.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CountryDocumentSubmission.Tests.Integration;

/// <summary>
/// Ensures integration tests run sequentially against the shared, inspectable
/// test LocalDB database configured in <c>appsettings.Test.json</c>.
/// </summary>
[CollectionDefinition("IntegrationDatabase")]
public sealed class IntegrationDatabaseCollection;

/// <summary>
/// Test helper that starts the real ASP.NET Core API in memory for each integration test.
/// Reads connection string, database name, data directory, storage path, and auth header name
/// from <c>backend\CountryDocumentSubmission.Tests\appsettings.Test.json</c>.
/// Transactional tables are cleared before each test starts so every test is isolated,
/// while keeping the database file intact afterwards so you can inspect it in Visual Studio.
/// </summary>
public sealed class TestApiFactory : WebApplicationFactory<Program>
{
    private readonly string _environmentName;
    private readonly string _userIdHeaderName;
    private readonly string _storageDir;
    private readonly string _testConnectionString;

    // Matches the API's JSON settings so enum values (like "Draft", "Approved") serialize/deserialize as text.
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public TestApiFactory()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.Test.json", optional: false, reloadOnChange: false)
            .Build();

        var rawConnectionString = config.GetConnectionString("TestConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:TestConnection is not configured in appsettings.Test.json.");

        var databaseName = config["TestDatabase:DatabaseName"]
            ?? throw new InvalidOperationException("TestDatabase:DatabaseName is not configured in appsettings.Test.json.");

        var configuredDataDir = config["TestDatabase:DataDirectory"] ?? "TestData";
        var storageSubfolder = config["TestDatabase:StorageSubfolder"] ?? "storage";
        _environmentName = config["Environment"] ?? "Development";
        _userIdHeaderName = config["Authentication:UserIdHeaderName"] ?? DevHeaderAuthenticationHandler.UserIdHeaderName;

        // Place the test .mdf and storage folder directly inside the test project's configured data folder.
        var testProjectDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
        var testDataDir = Path.IsPathRooted(configuredDataDir)
            ? Path.GetFullPath(configuredDataDir)
            : Path.GetFullPath(Path.Combine(testProjectDir, configuredDataDir));
        Directory.CreateDirectory(testDataDir);

        _storageDir = Path.IsPathRooted(storageSubfolder)
            ? Path.GetFullPath(storageSubfolder)
            : Path.GetFullPath(Path.Combine(testDataDir, storageSubfolder));

        var expanded = rawConnectionString.Replace("|TestDataDirectory|", testDataDir, StringComparison.OrdinalIgnoreCase);
        var csb = new SqlConnectionStringBuilder(expanded);
        if (string.IsNullOrWhiteSpace(csb.InitialCatalog))
        {
            csb.InitialCatalog = databaseName;
        }

        _testConnectionString = csb.ToString();

        ResetTransactionalDataIfDatabaseExists(csb.AttachDBFilename);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environmentName);

        // Point the API under test to the isolated test database & storage configured in appsettings.Test.json
        // so the live App_Data database is never modified by automated tests.
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(_testConnectionString));

            services.PostConfigure<StorageOptions>(options =>
            {
                options.RootPath = _storageDir;
            });

            services.PostConfigure<DevHeaderAuthenticationOptions>(DevHeaderAuthenticationHandler.SchemeName, options =>
            {
                options.UserIdHeaderName = _userIdHeaderName;
            });
        });
    }

    /// <summary>
    /// Creates an HTTP client pretending to be a specific seeded user (for example "editor-frd-1")
    /// by automatically attaching the configured auth header to every request. Pass null for an unauthenticated caller.
    /// </summary>
    public HttpClient CreateClientAs(string? userId)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        if (!string.IsNullOrEmpty(userId))
        {
            client.DefaultRequestHeaders.Add(_userIdHeaderName, userId);
        }

        return client;
    }

    /// <summary>
    /// Convenience helper to create a new submission via POST /api/submissions and return its details.
    /// </summary>
    public async Task<SubmissionDetailDto> CreateSubmissionAsync(
        HttpClient client,
        string countryCode = "FRD",
        string title = "FY2027 Freedonia Policy Decision",
        string? description = "Fictional test submission.")
    {
        var response = await client.PostAsJsonAsync(
            "/api/submissions",
            new CreateSubmissionRequest
            {
                CountryCode = countryCode,
                Title = title,
                Description = description
            },
            JsonOptions);

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SubmissionDetailDto>(JsonOptions))!;
    }

    /// <summary>
    /// Convenience helper to upload a real multipart/form-data document to POST /api/submissions/{id}/document.
    /// Turns the given text string into file bytes in memory and sends it just like a browser file upload.
    /// </summary>
    public static async Task<HttpResponseMessage> UploadDocumentAsync(
        HttpClient client,
        int submissionId,
        string fileName,
        string contentText,
        string contentType = "text/plain")
    {
        using var form = new MultipartFormDataContent();
        var bytes = Encoding.UTF8.GetBytes(contentText);
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse(contentType);
        form.Add(fileContent, "file", fileName);

        return await client.PostAsync($"/api/submissions/{submissionId}/document", form);
    }

    /// <summary>
    /// Clears transactional workflow tables and test storage before each test starts,
    /// while leaving the database file and seeded master tables intact so you can inspect them in Visual Studio.
    /// </summary>
    private void ResetTransactionalDataIfDatabaseExists(string mdfPath)
    {
        if (Directory.Exists(_storageDir))
        {
            try
            {
                Directory.Delete(_storageDir, recursive: true);
            }
            catch
            {
                // Best-effort cleanup of previous test uploads.
            }
        }

        if (string.IsNullOrWhiteSpace(mdfPath) || !File.Exists(mdfPath))
        {
            return;
        }

        using var conn = new SqlConnection(_testConnectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            IF OBJECT_ID(N'dbo.AuditEntries', N'U') IS NOT NULL DELETE FROM dbo.AuditEntries;
            IF OBJECT_ID(N'dbo.WorkflowSteps', N'U') IS NOT NULL DELETE FROM dbo.WorkflowSteps;
            IF OBJECT_ID(N'dbo.DocumentSnapshots', N'U') IS NOT NULL DELETE FROM dbo.DocumentSnapshots;
            IF OBJECT_ID(N'dbo.Submissions', N'U') IS NOT NULL DELETE FROM dbo.Submissions;
            """;
        cmd.ExecuteNonQuery();
    }
}
