namespace ZapCapture.Models;

/// <summary>
/// Represents a recording session with metadata and tracking information
/// </summary>
public class RecordingSession
{
    /// <summary>
    /// Gets or sets the unique identifier for this recording session
    /// </summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Gets or sets the start time of the recording
    /// </summary>
    public DateTime StartTime { get; set; }

    /// <summary>
    /// Gets or sets the end time of the recording (null if still recording)
    /// </summary>
    public DateTime? EndTime { get; set; }

    /// <summary>
    /// Gets the duration of the recording
    /// </summary>
    public TimeSpan Duration => EndTime?.Subtract(StartTime) ?? DateTime.Now.Subtract(StartTime);

    /// <summary>
    /// Gets or sets the file path where the recording is saved
    /// </summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the file size in bytes
    /// </summary>
    public long FileSizeBytes { get; set; }

    /// <summary>
    /// Gets or sets the recording options used for this session
    /// </summary>
    public RecordingOptions Options { get; set; } = new();

    /// <summary>
    /// Gets or sets the current status of the recording
    /// </summary>
    public RecordingStatus Status { get; set; } = RecordingStatus.Idle;

    /// <summary>
    /// Gets or sets any error message if the recording failed
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Gets or sets the creation timestamp
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// Gets the file size in a human-readable format
    /// </summary>
    public string FormattedFileSize
    {
        get
        {
            if (FileSizeBytes == 0) return "0 B";
            
            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            double len = FileSizeBytes;
            int order = 0;
            
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }
            
            return $"{len:0.##} {sizes[order]}";
        }
    }

    /// <summary>
    /// Gets the formatted duration string
    /// </summary>
    public string FormattedDuration
    {
        get
        {
            var duration = Duration;
            if (duration.TotalHours >= 1)
                return duration.ToString(@"h\:mm\:ss");
            else
                return duration.ToString(@"m\:ss");
        }
    }
}