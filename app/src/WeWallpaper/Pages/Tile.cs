// One wallpaper on the Library page. LibraryPage.xaml shows these values.
using System;
using System.ComponentModel;
using System.Windows.Media.Imaging;
using WeWallpaper.Core;

namespace WeWallpaper.Pages;

internal sealed class Tile : INotifyPropertyChanged
{
    // Weak, so the memory of a picture becomes free when it is no longer on the screen.
    private readonly WeakReference<BitmapSource?> picture = new(null);
    private bool isInUse;

    public Tile(Wallpaper wallpaper)
    {
        Wallpaper = wallpaper;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Wallpaper Wallpaper { get; }

    public string Title => Wallpaper.Title;

    public bool IsChosen { get; private set; }

    public string Kind
    {
        get
        {
            string kind = Texts.Get(Wallpaper.Type);
            if (isInUse) kind += " · " + Texts.Get("inUse");
            return kind;
        }
    }

    // Loads when the tile comes on the screen, because only then something asks for it.
    public BitmapSource? Picture
    {
        get
        {
            if (picture.TryGetTarget(out BitmapSource? loaded)) return loaded;
            Thumbnails.Load(Wallpaper, ShowPicture);
            return null;
        }
    }

    public void Show(string chosenFile, string fileInUse)
    {
        bool wasChosen = IsChosen;
        bool wasInUse = isInUse;
        IsChosen = HasFile(chosenFile);
        isInUse = HasFile(fileInUse);
        if (IsChosen != wasChosen) Tell(nameof(IsChosen));
        if (isInUse != wasInUse) Tell(nameof(Kind));
    }

    public bool HasFile(string file)
    {
        return string.Equals(Wallpaper.File, file, StringComparison.OrdinalIgnoreCase);
    }

    private void ShowPicture(BitmapSource loaded)
    {
        picture.SetTarget(loaded);
        Tell(nameof(Picture));
    }

    private void Tell(string property)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    }
}
