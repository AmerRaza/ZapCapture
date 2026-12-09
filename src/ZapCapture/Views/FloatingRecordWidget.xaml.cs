using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace ZapCapture.Views;

/// <summary>
/// Floating widget for easy screen recording area selection
/// </summary>
public partial class FloatingRecordWidget : Window
{
    private bool _isDragging = false;
    private System.Windows.Point _dragStartPoint;
    private bool _isRecording = false;
    private DateTime _recordingStartTime;
    private System.Windows.Threading.DispatcherTimer? _recordingTimer;

    public event EventHandler? AreaSelectionRequested;
    public event EventHandler? StopRecordingRequested;
    public event EventHandler? QuickRecordRequested;

    public FloatingRecordWidget()
    {
        InitializeComponent();
        
        // Set initial position (top-right corner)
        var screenWidth = SystemParameters.PrimaryScreenWidth;
        Left = screenWidth - Width - 50;
        Top = 50;
        
        // Enable dragging
        MouseLeftButtonDown += FloatingRecordWidget_MouseLeftButtonDown;
        MouseLeftButtonUp += FloatingRecordWidget_MouseLeftButtonUp;
        MouseMove += FloatingRecordWidget_MouseMove;
        MouseRightButtonDown += FloatingRecordWidget_MouseRightButtonDown;
        
        // Start subtle pulse animation
        StartPulseAnimation();
    }

    private void WidgetBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Prevent dragging when clicking the widget border
        e.Handled = true;
        
        if (!_isRecording)
        {
            // Trigger area selection
            AreaSelectionRequested?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            // Stop recording
            StopRecordingRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void WidgetBorder_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        // Hover effect - slightly larger and brighter
        var scaleTransform = new ScaleTransform(1.1, 1.1);
        WidgetBorder.RenderTransform = scaleTransform;
        WidgetBorder.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        
        // Animate the scale
        var animation = new DoubleAnimation(1.0, 1.1, TimeSpan.FromMilliseconds(150));
        scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    private void WidgetBorder_MouseLeave(object sender, MouseEventArgs e)
    {
        // Return to normal size
        var scaleTransform = WidgetBorder.RenderTransform as ScaleTransform ?? new ScaleTransform();
        var animation = new DoubleAnimation(1.1, 1.0, TimeSpan.FromMilliseconds(150));
        scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    private void FloatingRecordWidget_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource == WidgetBorder || e.OriginalSource == this)
        {
            _isDragging = true;
            _dragStartPoint = e.GetPosition(this);
            CaptureMouse();
        }
    }

    private void FloatingRecordWidget_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging)
        {
            _isDragging = false;
            ReleaseMouseCapture();
        }
    }

    private void FloatingRecordWidget_MouseMove(object sender, MouseEventArgs e)
    {
        if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
        {
            var currentPosition = e.GetPosition(this);
            var offset = currentPosition - _dragStartPoint;
            
            Left += offset.X;
            Top += offset.Y;
            
            // Keep widget on screen
            KeepOnScreen();
        }
    }

    private void FloatingRecordWidget_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Show context menu
        var contextMenu = new System.Windows.Controls.ContextMenu();
        
        var selectAreaItem = new System.Windows.Controls.MenuItem
        {
            Header = "🎯 Select Recording Area",
            IsEnabled = !_isRecording,
            FontWeight = FontWeights.Bold
        };
        selectAreaItem.Click += (s, args) => TriggerAreaSelection();
        
        var quickRecordItem = new System.Windows.Controls.MenuItem
        {
            Header = "⚡ Quick Record (Full Screen)",
            IsEnabled = !_isRecording
        };
        quickRecordItem.Click += (s, args) => TriggerQuickRecord();
        
        var stopRecordingItem = new System.Windows.Controls.MenuItem
        {
            Header = "⏹️ Stop Recording",
            IsEnabled = _isRecording,
            FontWeight = _isRecording ? FontWeights.Bold : FontWeights.Normal
        };
        stopRecordingItem.Click += (s, args) => StopRecordingRequested?.Invoke(this, EventArgs.Empty);
        
        contextMenu.Items.Add(selectAreaItem);
        contextMenu.Items.Add(quickRecordItem);
        contextMenu.Items.Add(stopRecordingItem);
        contextMenu.Items.Add(new System.Windows.Controls.Separator());
        
        var hideItem = new System.Windows.Controls.MenuItem
        {
            Header = "👁️ Hide Widget"
        };
        hideItem.Click += (s, args) => Hide();
        
        var exitItem = new System.Windows.Controls.MenuItem
        {
            Header = "❌ Exit ZapCapture"
        };
        exitItem.Click += (s, args) => System.Windows.Application.Current.Shutdown();
        
        contextMenu.Items.Add(hideItem);
        contextMenu.Items.Add(exitItem);
        
        contextMenu.IsOpen = true;
    }

    private void KeepOnScreen()
    {
        var screenWidth = SystemParameters.PrimaryScreenWidth;
        var screenHeight = SystemParameters.PrimaryScreenHeight;
        
        if (Left < 0) Left = 0;
        if (Top < 0) Top = 0;
        if (Left + Width > screenWidth) Left = screenWidth - Width;
        if (Top + Height > screenHeight) Top = screenHeight - Height;
    }

    private void StartPulseAnimation()
    {
        var pulseAnimation = new DoubleAnimation
        {
            From = 0.8,
            To = 1.0,
            Duration = TimeSpan.FromSeconds(2),
            RepeatBehavior = RepeatBehavior.Forever,
            AutoReverse = true
        };
        
        WidgetBorder.BeginAnimation(OpacityProperty, pulseAnimation);
    }

    public void SetRecordingState(bool isRecording)
    {
        _isRecording = isRecording;
        
        if (isRecording)
        {
            // Recording state - red pulsing
            WidgetBorder.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(244, 67, 54)); // Red
            WidgetBorder.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(198, 40, 40));
            StatusText.Text = "⏹️";
            
            // Start recording timer
            StartRecordingTimer();
            
            // Start recording animation
            StartRecordingAnimation();
        }
        else
        {
            // Ready state - blue
            WidgetBorder.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(33, 150, 243)); // Blue
            WidgetBorder.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(25, 118, 210));
            StatusText.Text = "📹";
            
            // Stop recording timer
            StopRecordingTimer();
            
            // Stop recording animation
            StopRecordingAnimation();
            StartPulseAnimation();
        }
    }

    private void StartRecordingAnimation()
    {
        // Stop pulse animation
        WidgetBorder.BeginAnimation(OpacityProperty, null);
        WidgetBorder.Opacity = 1.0;
        
        // Start recording ring animation
        AnimationRing.Opacity = 1.0;
        var scaleAnimation = new DoubleAnimation
        {
            From = 0.8,
            To = 1.2,
            Duration = TimeSpan.FromSeconds(1),
            RepeatBehavior = RepeatBehavior.Forever,
            AutoReverse = true
        };
        
        var opacityAnimation = new DoubleAnimation
        {
            From = 1.0,
            To = 0.3,
            Duration = TimeSpan.FromSeconds(1),
            RepeatBehavior = RepeatBehavior.Forever,
            AutoReverse = true
        };
        
        var scaleTransform = new ScaleTransform();
        AnimationRing.RenderTransform = scaleTransform;
        AnimationRing.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        
        scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnimation);
        scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnimation);
        AnimationRing.BeginAnimation(OpacityProperty, opacityAnimation);
    }

    private void StopRecordingAnimation()
    {
        // Stop all animations on the ring
        AnimationRing.BeginAnimation(OpacityProperty, null);
        if (AnimationRing.RenderTransform is ScaleTransform scaleTransform)
        {
            scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        }
        AnimationRing.Opacity = 0;
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Hide instead of close to keep widget available
        e.Cancel = true;
        Hide();
    }

    public void ShowWidget()
    {
        Show();
        Activate();
    }

    public void HideWidget()
    {
        Hide();
    }

    private void TriggerAreaSelection()
    {
        AreaSelectionRequested?.Invoke(this, EventArgs.Empty);
    }

    private void TriggerQuickRecord()
    {
        QuickRecordRequested?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateRecordingProgress(TimeSpan elapsed)
    {
        // Update the timer display with actual recording progress
        var totalSeconds = (int)elapsed.TotalSeconds;
        var minutes = totalSeconds / 60;
        var seconds = totalSeconds % 60;
        
        TimerText.Text = $"{minutes:D2}:{seconds:D2}";
    }

    private void StartRecordingTimer()
    {
        _recordingStartTime = DateTime.Now;
        
        // Show timer text
        TimerText.Visibility = Visibility.Visible;
        
        // Create and start timer
        _recordingTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _recordingTimer.Tick += RecordingTimer_Tick;
        _recordingTimer.Start();
        
        // Update immediately
        UpdateTimerDisplay();
    }

    private void StopRecordingTimer()
    {
        // Stop and cleanup timer
        _recordingTimer?.Stop();
        _recordingTimer = null;
        
        // Hide timer text
        TimerText.Visibility = Visibility.Collapsed;
    }

    private void RecordingTimer_Tick(object? sender, EventArgs e)
    {
        UpdateTimerDisplay();
    }

    private void UpdateTimerDisplay()
    {
        var elapsed = DateTime.Now - _recordingStartTime;
        var totalSeconds = (int)elapsed.TotalSeconds;
        var minutes = totalSeconds / 60;
        var seconds = totalSeconds % 60;
        
        TimerText.Text = $"{minutes:D2}:{seconds:D2}";
        
        // Add pulsing effect to the entire widget during recording
        var pulseAnimation = new DoubleAnimation
        {
            From = 0.9,
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(800),
            RepeatBehavior = RepeatBehavior.Forever,
            AutoReverse = true
        };
        
        WidgetBorder.BeginAnimation(OpacityProperty, pulseAnimation);
    }
}