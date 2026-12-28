using System.Diagnostics;
using FileProcessor.Api.Models;
using FileProcessor.Api.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FileProcessor.Api.Endpoints;

public static class FileEndpoints
{
    private const int MaxRequestSize = 10 * 1024 * 1024;

    public static void MapFileEndpoints(this IEndpointRouteBuilder app)
    {
        var files = app.MapGroup("/api/files")
            .WithTags("Files")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        // Antiforgery only matters for cookie auth, callers here send a header
        files.MapPost("/", UploadAsync)
            .WithSummary("Summarize a CSV column")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestSize))
            .DisableAntiforgery();

        files.MapGet("/report", (FileTracker tracker) => tracker.GetReport())
            .WithSummary("Get counts and recent files");
    }

    private static async Task<Results<Ok<CsvSummary>, ProblemHttpResult>> UploadAsync(
        IFormFile file,
        [FromForm] string column,
        CsvProcessor processor,
        FileTracker tracker,
        ILogger<Program> logger,
        CancellationToken cancellationToken)
    {
        var fileName = Path.GetFileName(file.FileName);
        if (!Path.GetExtension(fileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            return TypedResults.Problem("Only .csv files are supported.",
                statusCode: StatusCodes.Status415UnsupportedMediaType);
        }

        if (string.IsNullOrWhiteSpace(column))
        {
            return TypedResults.Problem("The 'column' field is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var startedAt = DateTimeOffset.UtcNow;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            await using var stream = file.OpenReadStream();
            var summary = await processor.SummarizeAsync(stream, column.Trim(), cancellationToken);

            var elapsed = stopwatch.Elapsed.TotalMilliseconds;
            tracker.Add(new ProcessedFile(fileName, file.Length, startedAt, elapsed, Succeeded: true));
            logger.LogInformation("Processed {FileName}: {RowCount} rows in {ElapsedMs} ms",
                fileName, summary.RowCount, elapsed);

            return TypedResults.Ok(summary);
        }
        catch (InvalidCsvException ex)
        {
            tracker.Add(new ProcessedFile(fileName, file.Length, startedAt,
                stopwatch.Elapsed.TotalMilliseconds, Succeeded: false, ex.Message));
            logger.LogWarning("Could not process {FileName}: {Error}", fileName, ex.Message);

            return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
