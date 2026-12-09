using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ZapCapture.Views;

/// <summary>
/// Area selection overlay for screen recording
/// </summary>
public partial class AreaSelectionOverlay : Window
{
    private bool _isDragging;
    private System.Windows.Point _startPoint;
    private System.Windows.Point _endPoint;

    public Rect SelectedArea { get; private set; }
    public bool AreaSelected { get; private set; }

    public AreaSelectionOverlay()
    {
        InitializeComponent();
        
        // Set window to cover all screens
        var totalBounds = GetTotalScreenBounds();
        Left = totalBounds.Left;
        Top = totalBounds.Top;
        Width = totalBounds.Width;
        Height = totalBounds.Height;
        
        // Handle mouse events
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        KeyDown += OnKeyDown;
        
        // Ensure window can receive keyboard input
        Focusable = true;
        Focus();
    }

    private void OnMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _isDragging = true;
        _startPoint = e.GetPosition(this);
        _endPoint = _startPoint;
        
        SelectionRectangle.Visibility = Visibility.Visible;
        UpdateSelectionRectangle();
        
        CaptureMouse();
    }

    private void OnMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        var currentPos = e.GetPosition(this);
        
        if (_isDragging)
        {
            _endPoint = currentPos;
            UpdateSelectionRectangle();
        }
        else
        {
            // Show crosshair guides when not dragging
            UpdateCrosshairGuides(currentPos);
        }
    }

    private void OnMouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_isDragging)
        {
            _isDragging = false;
            ReleaseMouseCapture();
            
            // Calculate selected area in screen coordinates
            var left = Math.Min(_startPoint.X, _endPoint.X);
            var top = Math.Min(_startPoint.Y, _endPoint.Y);
            var width = Math.Abs(_endPoint.X - _startPoint.X);
            var height = Math.Abs(_endPoint.Y - _startPoint.Y);
            
            // Only accept selection if it has meaningful size
            if (width > 10 && height > 10)
            {
                // Ensure dimensions are even numbers for H.264 encoding
                width = Math.Floor(width / 2) * 2;
                height = Math.Floor(height / 2) * 2;
                
                // Ensure minimum size after rounding
                if (width < 2) width = 2;
                if (height < 2) height = 2;
                
                // Convert overlay coordinates to actual screen coordinates
                var screenLeft = left + Left;
                var screenTop = top + Top;
                
                // Debug logging to understand coordinate conversion
                System.Diagnostics.Debug.WriteLine($"Area Selection Debug:");
                System.Diagnostics.Debug.WriteLine($"  Overlay position: Left={Left}, Top={Top}");
                System.Diagnostics.Debug.WriteLine($"  Selection in overlay: left={left}, top={top}, width={width}, height={height}");
                System.Diagnostics.Debug.WriteLine($"  Calculated screen coords: screenLeft={screenLeft}, screenTop={screenTop}");
                
                // Try direct screen coordinates without overlay offset
                // The overlay should already be positioned correctly, so use direct coordinates
                SelectedArea = new Rect(left, top, width, height);
                AreaSelected = true;
                DialogResult = true;
                Close();
            }
            else
            {
                // Reset selection if too small
                SelectionRectangle.Visibility = Visibility.Collapsed;
            }
        }
    }

    private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            AreaSelected = false;
            DialogResult = false;
            Close();
        }
        else if (e.Key == Key.Enter || e.Key == Key.Return)
        {
            // Select full screen
            var totalBounds = GetTotalScreenBounds();
            SelectedArea = totalBounds;
            AreaSelected = true;
            DialogResult = true;
            Close();
        }
        else if (e.Key == Key.F11)
        {
            // Alternative full screen shortcut
            var totalBounds = GetTotalScreenBounds();
            SelectedArea = totalBounds;
            AreaSelected = true;
            DialogResult = true;
            Close();
        }
    }

    private void UpdateSelectionRectangle()
    {
        var left = Math.Min(_startPoint.X, _endPoint.X);
        var top = Math.Min(_startPoint.Y, _endPoint.Y);
        var width = Math.Abs(_endPoint.X - _startPoint.X);
        var height = Math.Abs(_endPoint.Y - _startPoint.Y);
        
        // Use Canvas positioning for accurate placement
        Canvas.SetLeft(SelectionRectangle, left);
        Canvas.SetTop(SelectionRectangle, top);
        SelectionRectangle.Width = width;
        SelectionRectangle.Height = height;
        
        // Update overlay to show selected area
        UpdateOverlayMask(new Rect(left, top, width, height));
    }

    private void UpdateOverlayMask(Rect selectedRect)
    {
        // Create a geometry that covers the entire screen except the selected area
        var fullRect = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight));
        var selectedGeometry = new RectangleGeometry(selectedRect);
        
        var combinedGeometry = new CombinedGeometry(
            GeometryCombineMode.Exclude,
            fullRect,
            selectedGeometry);
        
        OverlayRectangle.Clip = combinedGeometry;
    }

    private void UpdateCrosshairGuides(System.Windows.Point mousePos)
    {
        // Show subtle crosshair guides to help with precision
        HorizontalGuide.Visibility = Visibility.Visible;
        VerticalGuide.Visibility = Visibility.Visible;
        
        HorizontalGuide.Margin = new Thickness(0, mousePos.Y, 0, 0);
        VerticalGuide.Margin = new Thickness(mousePos.X, 0, 0, 0);
    }

    private Rect GetTotalScreenBounds()
    {
        var left = double.MaxValue;
        var top = double.MaxValue;
        var right = double.MinValue;
        var bottom = double.MinValue;
        
        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
        {
            left = Math.Min(left, screen.Bounds.Left);
            top = Math.Min(top, screen.Bounds.Top);
            right = Math.Max(right, screen.Bounds.Right);
            bottom = Math.Max(bottom, screen.Bounds.Bottom);
        }
        
        return new Rect(left, top, right - left, bottom - top);
    }
}