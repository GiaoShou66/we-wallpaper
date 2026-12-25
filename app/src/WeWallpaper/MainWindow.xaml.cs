// The window: a menu on the left and one page on the right. Closing it does not stop the app.
using System.Windows;
using System.Windows.Controls;
using WeWallpaper.Pages;

namespace WeWallpaper;

public partial class MainWindow : Window
{
    private readonly UserControl[] pages; // in the order of the menu

    internal MainWindow(Controller controller)
    {
        InitializeComponent();
        pages = new UserControl[]
        {
            new LibraryPage(controller), new SettingsPage(controller), new StatusPage(controller), new AboutPage()
        };
        Menu.SelectionChanged += (sender, change) => ShowChosenPage();
        controller.Changed += Refresh;
        Closed += (sender, end) => controller.Changed -= Refresh;
        Activated += (sender, activation) => Refresh(); // Wallpaper Engine may have started or stopped meanwhile

        if (controller.IsFirstStart) ShowPage(new WelcomePage(() => Menu.SelectedIndex = 0));
        else Menu.SelectedIndex = 0;
    }

    private void ShowChosenPage()
    {
        if (Menu.SelectedIndex < 0) return; // a click with Ctrl takes the choice away
        ShowPage(pages[Menu.SelectedIndex]);
    }

    private void ShowPage(UserControl page)
    {
        Page.Content = page;
        Refresh();
    }

    // Only the page that can be seen.
    private void Refresh()
    {
        if (Page.Content is IPage page) page.Refresh();
    }
}
