using System.IO;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Interface for file management functionality
/// </summary>
public interface IFileManager
{
    /// <summary>
    /// Generates a unique filename for a new recording
    /// </summary>
    /// <param name="outputDirectory">The output directory</param>
    /// <param name="prefix">Optional filename prefix</param>
    /// <param name="extension">File extension (default: .mp4)</param>
    /// <returns>Full path to the new file</returns>
    string GenerateRecordingFilename(string outputDirectory, string? prefix = null, string extension = ".mp4");

    /// <summary>
    /// Generates a unique filename for a new recording with mode-specific prefix
    /// </summary>
    /// <param name="outputDirectory">The output directory</param>
    /// <param name="mode">Recording mode (Zap or Long)</param>
    /// <param name="extension">File extension (default: .mp4)</param>
    /// <returns>Full path to the new file</returns>
    string GenerateRecordingFilename(string outputDirectory, RecordingMode mode, string extension = ".mp4");

    /// <summary>
    /// Adds a file to the recent files list
    /// </summary>
    /// <param name="filePath">Path to the file</param>
    void AddToRecentFiles(string filePath);

    /// <summary>
    /// Gets the list of recent files
    /// </summary>
    /// <returns>List of recent file paths</returns>
    List<string> GetRecentFiles();

    /// <summary>
    /// Cleans up old or invalid files from the recent files list
    /// </summary>
    void CleanupRecentFiles();

    /// <summary>
    /// Opens a file with the default application
    /// </summary>
    /// <param name="filePath">Path to the file</param>
    /// <returns>True if successful</returns>
    bool OpenFile(string filePath);

    /// <summary>
    /// Shows a file in Windows Explorer
    /// </summary>
    /// <param name="filePath">Path to the file</param>
    /// <returns>True if successful</returns>
    bool ShowFileInExplorer(string filePath);

    /// <summary>
    /// Opens a directory in Windows Explorer
    /// </summary>
    /// <param name="directoryPath">Path to the directory</param>
    /// <returns>True if successful</returns>
    bool OpenDirectory(string directoryPath);

    /// <summary>
    /// Gets file information including size and creation date
    /// </summary>
    /// <param name="filePath">Path to the file</param>
    /// <returns>File information or null if file doesn't exist</returns>
    FileInformation? GetFileInformation(string filePath);

    /// <summary>
    /// Calculates the total size of all recordings in a directory
    /// </summary>
    /// <param name="directoryPath">Path to the directory</param>
    /// <returns>Total size in bytes</returns>
    long CalculateDirectorySize(string directoryPath);

    /// <summary>
    /// Checks available disk space in the output directory
    /// </summary>
    /// <param name="directoryPath">Path to check</param>
    /// <returns>Available space in bytes</returns>
    long GetAvailableDiskSpace(string directoryPath);

    /// <summary>
    /// Validates that a file path is valid and writable
    /// </summary>
    /// <param name="filePath">Path to validate</param>
    /// <returns>True if valid and writable</returns>
    bool ValidateFilePath(string filePath);

    /// <summary>
    /// Creates a backup copy of a file
    /// </summary>
    /// <param name="filePath">Original file path</param>
    /// <param name="backupDirectory">Backup directory (optional)</param>
    /// <returns>Path to backup file or null if failed</returns>
    string? CreateBackup(string filePath, string? backupDirectory = null);

    /// <summary>
    /// Event raised when a file operation completes
    /// </summary>
    event EventHandler<FileOperationEventArgs>? FileOperationCompleted;
}

/// <summary>
/// File information structure
/// </summary>
public class FileInformation
{
    /// <summary>
    /// Gets or sets the file path
    /// </summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the file name
    /// </summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the file size in bytes
    /// </summary>
    public long SizeBytes { get; set; }

    /// <summary>
    /// Gets or sets the file creation date
    /// </summary>
    public DateTime CreatedDate { get; set; }

    /// <summary>
    /// Gets or sets the file modification date
    /// </summary>
    public DateTime ModifiedDate { get; set; }

    /// <summary>
    /// Gets the formatted file size
    /// </summary>
    public string FormattedSize
    {
        get
        {
            if (SizeBytes == 0) return "0 B";
            
            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            double len = SizeBytes;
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
    /// Gets the file extension
    /// </summary>
    public string Extension => Path.GetExtension(FilePath);

    /// <summary>
    /// Gets whether the file exists
    /// </summary>
    public bool Exists => File.Exists(FilePath);
}

/// <summary>
/// Event arguments for file operations
/// </summary>
public class FileOperationEventArgs : EventArgs
{
    /// <summary>
    /// Gets the operation type
    /// </summary>
    public FileOperationType Operation { get; }

    /// <summary>
    /// Gets the file path
    /// </summary>
    public string FilePath { get; }

    /// <summary>
    /// Gets whether the operation was successful
    /// </summary>
    public bool Success { get; }

    /// <summary>
    /// Gets the error message if operation failed
    /// </summary>
    public string? ErrorMessage { get; }

    public FileOperationEventArgs(FileOperationType operation, string filePath, bool success, string? errorMessage = null)
    {
        Operation = operation;
        FilePath = filePath;
        Success = success;
        ErrorMessage = errorMessage;
    }
}

/// <summary>
/// File operation types
/// </summary>
public enum FileOperationType
{
    /// <summary>
    /// File was opened
    /// </summary>
    Open,

    /// <summary>
    /// File was shown in explorer
    /// </summary>
    ShowInExplorer,

    /// <summary>
    /// Directory was opened
    /// </summary>
    OpenDirectory,

    /// <summary>
    /// File was added to recent files
    /// </summary>
    AddToRecent,

    /// <summary>
    /// File was backed up
    /// </summary>
    Backup,

    /// <summary>
    /// Recent files were cleaned up
    /// </summary>
    CleanupRecent
}