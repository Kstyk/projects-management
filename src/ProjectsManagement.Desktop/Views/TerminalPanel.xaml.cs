using System.Windows.Controls.Primitives;

namespace ProjectsManagement.Desktop.Views;

/// <summary>Tabs of the built-in terminal; the logic is in <c>TerminalsViewModel</c>.</summary>
public partial class TerminalPanel
{
    private const double MinTerminalHeight = 140;

    public TerminalPanel()
    {
        InitializeComponent();
    }

    /// <summary>Dragging the top edge up makes the panel taller, leaving room for the page above.</summary>
    private void OnResizeDrag(object sender, DragDeltaEventArgs e)
    {
        var available = (Parent as System.Windows.FrameworkElement)?.ActualHeight ?? double.MaxValue;
        Height = Math.Clamp(ActualHeight - e.VerticalChange, MinTerminalHeight, Math.Max(MinTerminalHeight, available - 200));
    }
}
