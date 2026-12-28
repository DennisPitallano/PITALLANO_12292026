using FileProcessor.Api.Models;
using FileProcessor.Api.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;

namespace FileProcessor.Tests;

public sealed class FileTrackerTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("file-processor-");

    private string HistoryPath => Path.Combine(_directory.FullName, "history.jsonl");

    public void Dispose() => _directory.Delete(recursive: true);

    private FileTracker CreateTracker()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("Tracking:FilePath", HistoryPath)])
            .Build();
        var environment = new HostingEnvironment { ContentRootPath = _directory.FullName };

        return new FileTracker(
            new ProcessedFileStore(configuration, environment, NullLogger<ProcessedFileStore>.Instance));
    }

    private static ProcessedFile Processed(string name, bool succeeded = true) =>
        new(name, 10, DateTimeOffset.UtcNow, 1, succeeded);

    [Fact]
    public void Counts_successes_and_failures()
    {
        var tracker = CreateTracker();
        tracker.Add(Processed("a.csv"));
        tracker.Add(Processed("b.csv", succeeded: false));
        tracker.Add(Processed("c.csv"));

        var report = tracker.GetReport();

        Assert.Equal(3, report.Total);
        Assert.Equal(2, report.Succeeded);
        Assert.Equal(1, report.Failed);
        Assert.Equal(["c.csv", "b.csv", "a.csv"], report.RecentFiles.Select(f => f.FileName));
    }

    [Fact]
    public void Drops_the_oldest_files_but_keeps_counting()
    {
        var tracker = CreateTracker();
        for (var i = 0; i <= FileTracker.MaxRecentFiles; i++)
        {
            tracker.Add(Processed($"{i}.csv"));
        }

        var report = tracker.GetReport();

        Assert.Equal(FileTracker.MaxRecentFiles + 1, report.Total);
        Assert.Equal(FileTracker.MaxRecentFiles, report.RecentFiles.Count);
        Assert.DoesNotContain(report.RecentFiles, f => f.FileName == "0.csv");
    }

    [Fact]
    public void Restores_the_report_after_a_restart()
    {
        var tracker = CreateTracker();
        tracker.Add(Processed("a.csv"));
        tracker.Add(Processed("b.csv", succeeded: false));
        var before = tracker.GetReport();

        var after = CreateTracker().GetReport();

        Assert.Equal(before.RecentFiles, after.RecentFiles);
        Assert.Equal(1, after.Succeeded);
        Assert.Equal(1, after.Failed);
    }

    [Fact]
    public void Survives_a_half_written_entry()
    {
        CreateTracker().Add(Processed("a.csv"));
        File.AppendAllText(HistoryPath, Environment.NewLine + "{\"fileName\":\"b.c");
        CreateTracker().Add(Processed("c.csv"));

        var report = CreateTracker().GetReport();

        Assert.Equal(["c.csv", "a.csv"], report.RecentFiles.Select(f => f.FileName));
    }

    [Fact]
    public void Keeps_tracking_when_the_file_cannot_be_written()
    {
        var tracker = CreateTracker();
        Directory.CreateDirectory(HistoryPath);

        tracker.Add(Processed("a.csv"));

        Assert.Equal(1, tracker.GetReport().Total);
    }

    [Fact]
    public void Does_not_lose_simultaneous_uploads()
    {
        var tracker = CreateTracker();

        Parallel.For(0, 50, i => tracker.Add(Processed($"{i}.csv")));

        Assert.Equal(50, tracker.GetReport().Total);
        Assert.Equal(50, CreateTracker().GetReport().Total);
    }
}
