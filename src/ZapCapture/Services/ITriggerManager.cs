using System.Windows.Input;
using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Interface for managing recording trigger mechanisms
/// </summary>
public interface ITriggerManager : IDisposable
{
    /// <summary>
    /// Gets a value indicating whether trigger detection is enabled
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Enables trigger detection
    /// </summary>
    void Enable();

    /// <summary>
    /// Disables trigger detection
    /// </summary>
    void Disable();

    /// <summary>
    /// Gets or sets the long click duration threshold (in milliseconds)
    /// </summary>
    int LongClickDurationMs { get; set; }

    /// <summary>
    /// Gets a value indicating whether long click detection is enabled
    /// </summary>
    bool IsLongClickEnabled { get; set; }

    /// <summary>
    /// Gets a value indicating whether Esc key termination is enabled
    /// </summary>
    bool IsEscKeyEnabled { get; set; }

    /// <summary>
    /// Gets or sets the current recording mode (Zap or Long)
    /// </summary>
    RecordingMode CurrentRecordingMode { get; set; }

    /// <summary>
    /// Event raised when a recording trigger is activated
    /// </summary>
    event EventHandler<RecordingTriggerEventArgs>? TriggerActivated;

    /// <summary>
    /// Event raised when a recording termination trigger is activated
    /// </summary>
    event EventHandler<RecordingTriggerEventArgs>? TerminationTriggerActivated;

    /// <summary>
    /// Checks if any trigger conflicts exist with current configuration
    /// </summary>
    /// <returns>List of trigger conflicts, empty if no conflicts</returns>
    List<TriggerConflict> CheckForConflicts();

    /// <summary>
    /// Resolves trigger conflicts by adjusting configuration
    /// </summary>
    /// <param name="conflicts">List of conflicts to resolve</param>
    /// <returns>True if conflicts were resolved, false otherwise</returns>
    bool ResolveConflicts(List<TriggerConflict> conflicts);
}