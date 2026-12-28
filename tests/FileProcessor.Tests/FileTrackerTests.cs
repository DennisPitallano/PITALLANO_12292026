using FileProcessor.Api.Models;
using FileProcessor.Api.Services;

namespace FileProcessor.Tests;

public class FileTrackerTests
{
    private static ProcessedFile File(string name, bool succeeded = true) =>
        new(name, 10, DateTimeOffset.UtcNow, 1, succeeded);

    [Fact]
    public void Counts_successes_and_failures()
    {
        var tracker = new FileTracker();
        tracker.Add(File("a.csv"));
        tracker.Add(File("b.csv", succeeded: false));
        tracker.Add(File("c.csv"));

        var report = tracker.GetReport();

        Assert.Equal(3, report.Total);
        Assert.Equal(2, report.Succeeded);
        Assert.Equal(1, report.Failed);
        Assert.Equal(["c.csv", "b.csv", "a.csv"], report.RecentFiles.Select(f => f.FileName));
    }

    [Fact]
    public void Drops_the_oldest_files_but_keeps_counting()
    {
        var tracker = new FileTracker();
        for (var i = 0; i <= FileTracker.MaxRecentFiles; i++)
        {
            tracker.Add(File($"{i}.csv"));
        }

        var report = tracker.GetReport();

        Assert.Equal(FileTracker.MaxRecentFiles + 1, report.Total);
        Assert.Equal(FileTracker.MaxRecentFiles, report.RecentFiles.Count);
        Assert.DoesNotContain(report.RecentFiles, f => f.FileName == "0.csv");
    }
}
