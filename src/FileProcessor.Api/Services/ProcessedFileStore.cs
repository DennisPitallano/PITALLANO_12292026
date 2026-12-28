using System.Text.Json;
using FileProcessor.Api.Models;

namespace FileProcessor.Api.Services;

/// <summary>
/// Stores processed files on disk, one JSON object per line.
/// </summary>
public class ProcessedFileStore
{
    private readonly string _path;
    private readonly ILogger<ProcessedFileStore> _logger;

    public ProcessedFileStore(
        IConfiguration configuration, IHostEnvironment environment, ILogger<ProcessedFileStore> logger)
    {
        var path = configuration["Tracking:FilePath"];
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("Tracking:FilePath is not configured.");
        }

        _path = Path.GetFullPath(path, environment.ContentRootPath);
        _logger = logger;

        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
    }

    public IEnumerable<ProcessedFile> Load()
    {
        if (!File.Exists(_path))
        {
            yield break;
        }

        foreach (var line in File.ReadLines(_path))
        {
            if (TryParse(line) is { } file)
            {
                yield return file;
            }
        }
    }

    public void Append(ProcessedFile file)
    {
        try
        {
            // Starting with the line break keeps a half-written entry from spoiling the next one
            File.AppendAllText(_path, Environment.NewLine + JsonSerializer.Serialize(file, JsonSerializerOptions.Web));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The upload itself worked, so don't fail it over the history
            _logger.LogError(ex, "Could not save {FileName} to {Path}", file.FileName, _path);
        }
    }

    private ProcessedFile? TryParse(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ProcessedFile>(line, JsonSerializerOptions.Web);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Skipped an unreadable entry in {Path}", _path);
            return null;
        }
    }
}
