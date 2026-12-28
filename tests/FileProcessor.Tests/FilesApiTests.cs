using System.Net;
using System.Net.Http.Json;
using FileProcessor.Api.Middleware;
using FileProcessor.Api.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FileProcessor.Tests;

public sealed class FilesApiTests : IDisposable
{
    private const string ApiKey = "test-key";

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("file-processor-");
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public FilesApiTests()
    {
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder
                .UseSetting("ApiKey", ApiKey)
                .UseSetting("Tracking:FilePath", Path.Combine(_directory.FullName, "history.jsonl")));
        _client = _factory.CreateClient();
        _client.DefaultRequestHeaders.Add(ApiKeyMiddleware.HeaderName, ApiKey);
    }

    public void Dispose()
    {
        _factory.Dispose();
        _directory.Delete(recursive: true);
    }

    private Task<HttpResponseMessage> Upload(string content, string fileName = "sales.csv", string? column = "price")
    {
        var form = new MultipartFormDataContent { { new StringContent(content), "file", fileName } };
        if (column is not null)
        {
            form.Add(new StringContent(column), "column");
        }

        return _client.PostAsync("/api/files", form);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wrong-key")]
    public async Task Rejects_requests_without_a_valid_key(string? key)
    {
        _client.DefaultRequestHeaders.Remove(ApiKeyMiddleware.HeaderName);
        if (key is not null)
        {
            _client.DefaultRequestHeaders.Add(ApiKeyMiddleware.HeaderName, key);
        }

        var upload = await Upload("price\n1\n");
        var report = await _client.GetAsync("/api/files/report");

        Assert.Equal(HttpStatusCode.Unauthorized, upload.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, report.StatusCode);
    }

    [Fact]
    public async Task Upload_returns_the_summary()
    {
        var response = await Upload("item,price\npen,1\nbook,3\n");

        response.EnsureSuccessStatusCode();
        var summary = await response.Content.ReadFromJsonAsync<CsvSummary>();
        Assert.Equal(new CsvSummary("price", 2, 0, 4, 2, 1, 3), summary);
    }

    [Fact]
    public async Task Upload_rejects_other_file_types()
    {
        var response = await Upload("{}", "data.json");

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Upload_requires_a_column(string? column)
    {
        var response = await Upload("price\n1\n", column: column);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Report_includes_good_and_bad_files()
    {
        await Upload("price\n1\n", "good.csv");
        var bad = await Upload("quantity\n1\n", "bad.csv");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var report = await _client.GetFromJsonAsync<FileReport>("/api/files/report");

        Assert.NotNull(report);
        Assert.Equal(1, report.Succeeded);
        Assert.Equal(1, report.Failed);
        Assert.Equal(["bad.csv", "good.csv"], report.RecentFiles.Select(f => f.FileName));
    }

    [Theory]
    [InlineData("Development", HttpStatusCode.OK)]
    [InlineData("Production", HttpStatusCode.NotFound)]
    public async Task Docs_are_only_served_in_development(string environment, HttpStatusCode expected)
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseEnvironment(environment));

        var response = await factory.CreateClient().GetAsync("/scalar/");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Health_check_does_not_need_a_key()
    {
        _client.DefaultRequestHeaders.Clear();

        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
