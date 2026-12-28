namespace FileProcessor.Api.Models;

public record FileReport(int Total, int Succeeded, int Failed, IReadOnlyList<ProcessedFile> RecentFiles);
