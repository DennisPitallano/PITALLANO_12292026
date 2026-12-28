using FileProcessor.Api.Models;

namespace FileProcessor.Api.Services;

/// <summary>
/// Keeps upload counts and the latest uploads in memory. Everything resets when the app restarts.
/// </summary>
public class FileTracker
{
    public const int MaxRecentFiles = 100;

    private readonly Lock _lock = new();
    private readonly Queue<ProcessedFile> _recentFiles = new();
    private int _succeeded;
    private int _failed;

    public void Add(ProcessedFile file)
    {
        lock (_lock)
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

    public FileReport GetReport()
    {
        lock (_lock)
        {
            return new FileReport(_succeeded + _failed, _succeeded, _failed, _recentFiles.Reverse().ToList());
        }
    }
}
