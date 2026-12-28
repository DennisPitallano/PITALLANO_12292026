namespace FileProcessor.Api.Models;

public record ProcessedFile(
    string FileName,
    long SizeInBytes,
    DateTimeOffset ProcessedAt,
    double DurationMs,
    bool Succeeded,
    string? Error = null);
