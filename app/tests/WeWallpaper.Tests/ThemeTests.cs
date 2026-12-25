// The theme must bring its colors. Without them, open lists are see-through and check boxes have no border.
using System.Threading;
using System.Windows.Media;
using Xunit;

namespace WeWallpaper.Tests;

public sealed class ThemeTests
{
    [Fact]
    public void OpenListsHaveASolidBackground()
    {
        int alpha = 0;
        Thread screen = new(() =>
        {
            App app = new();
            app.InitializeComponent();
            if (app.TryFindResource("ComboBoxDropDownBackground") is SolidColorBrush brush) alpha = brush.Color.A;
        });
        screen.SetApartmentState(ApartmentState.STA); // WPF needs this
        screen.Start();
        screen.Join();
        Assert.Equal(255, alpha);
    }
}
