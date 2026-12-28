using FileProcessor.Api.Models;

namespace FileProcessor.Api.Services;

/// <summary>
/// Keeps upload counts and the latest uploads in memory, and saves each upload so they survive a restart.
/// </summary>
public class FileTracker
{
    public const int MaxRecentFiles = 100;

    private readonly Lock _lock = new();
    private readonly Queue<ProcessedFile> _recentFiles = new();
    private readonly ProcessedFileStore _store;
    private int _succeeded;
    private int _failed;

    public FileTracker(ProcessedFileStore store)
    {
        _store = store;

        foreach (var file in store.Load())
        {
            Remember(file);
        }
    }

    public void Add(ProcessedFile file)
    {
        lock (_lock)
        {
            Remember(file);
            _store.Append(file);
        }
    }

    public FileReport GetReport()
    {
        lock (_lock)
        {
            return new FileReport(_succeeded + _failed, _succeeded, _failed, _recentFiles.Reverse().ToList());
        }
    }

    private void Remember(ProcessedFile file)
    {
        if (file.Succeeded)
        {
            _succeeded++;
        }
        else
        {
            _failed++;
        }

        _recentFiles.Enqueue(file);
        if (_recentFiles.Count > MaxRecentFiles)
        {
            _recentFiles.Dequeue();
        }
    }
}
