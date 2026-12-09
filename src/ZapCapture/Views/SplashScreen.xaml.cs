using System.Windows;
using System.Windows.Threading;
using Application = System.Windows.Application;

namespace ZapCapture.Views;

/// <summary>
/// Interaction logic for SplashScreen.xaml
/// </summary>
public partial class SplashScreen : Window
{
    private readonly DispatcherTimer _timer;
    private bool _forceClose = false;

    public SplashScreen()
    {
        InitializeComponent();
        
        // Set up auto-close timer as a safety measure
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(10) // Auto-close after 10 seconds max
        };
        _timer.Tick += Timer_Tick;
        _timer.Start();
    }

    /// <summary>
    /// Updates the loading message displayed on the splash screen
    /// </summary>
    /// <param name="message">The message to display</param>
    public void UpdateLoadingMessage(string message)
    {
        try
        {
            if (LoadingMessageTextBlock != null)
            {
                LoadingMessageTextBlock.Text = message;
            }
        }
        catch (Exception)
        {
            // Ignore errors during splash screen updates
        }
    }

    /// <summary>
    /// Updates the progress bar value
    /// </summary>
    /// <param name="progress">Progress value between 0 and 100</param>
    public void UpdateProgress(double progress)
    {
        try
        {
            if (LoadingProgressBar != null)
            {
                LoadingProgressBar.Value = Math.Max(0, Math.Min(100, progress));
            }
        }
        catch (Exception)
        {
            // Ignore errors during splash screen updates
        }
    }

    /// <summary>
    /// Forces the splash screen to close immediately
    /// </summary>
    public void ForceClose()
    {
        try
        {
            _forceClose = true;
            _timer?.Stop();
            
            if (Application.Current?.Dispatcher.CheckAccess() == true)
            {
                Close();
            }
            else
            {
                Application.Current?.Dispatcher.Invoke(Close);
            }
        }
        catch (Exception)
        {
            // Ignore errors during splash screen closing
        }
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        // Auto-close after timeout
        ForceClose();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        try
        {
            _timer?.Stop();
            
            // Only allow closing if forced or if the timer expired
            if (!_forceClose)
            {
                e.Cancel = true;
                return;
            }
        }
        catch (Exception)
        {
            // Ignore errors during closing
        }
        
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        try
        {
            _timer?.Stop();
        }
        catch (Exception)
        {
            // Ignore errors during cleanup
        }
        
        base.OnClosed(e);
    }
}