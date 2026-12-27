using Avalonia.Controls;

namespace Jamm.Gui;

/// <summary>Decorative header picture: the fishing cat at sunset.</summary>
public sealed partial class SkyArt : UserControl
{
    /// <summary>Creates the picture.</summary>
    public SkyArt()
    {
        InitializeComponent();
        // Small windows need this space for the header controls.
        SizeChanged += (_, e) => Boat.IsVisible = Sun.IsVisible = e.NewSize.Width >= 1160;
    }
}
