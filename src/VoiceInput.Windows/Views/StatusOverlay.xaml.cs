using System.Windows.Media;

namespace VoiceInput.Windows.Views;

public partial class StatusOverlay : System.Windows.Window
{
    public StatusOverlay() => InitializeComponent();

    public void ShowStatus(string text, string color = "#58D68D")
    {
        StatusText.Text = text;
        Indicator.Fill = (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(color)!;
        if (!IsVisible) Show();
    }

    public void HideStatus() => Hide();

    public void SetLevel(float level)
    {
        var size = 9 + Math.Clamp(level, 0, 1) * 9;
        Indicator.Width = size;
        Indicator.Height = size;
    }
}
