// The Library page: every wallpaper as a small picture, with search and a filter for the type.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using WeWallpaper.Core;

namespace WeWallpaper.Pages;

public partial class LibraryPage : UserControl, IPage
{
    private const double SmallestTile = 136;
    private const double Gap = 6; // right of every tile
    private const double Edges = 12; // left and right of the picture in a tile

    private readonly Controller controller;
    private IReadOnlyList<Wallpaper> wallpapers = new List<Wallpaper>(); // the ones that have a tile
    private List<Tile> tiles = new();
    private int columns;
    private string chosenFile = ""; // the wallpaper in the bar at the bottom

    internal LibraryPage(Controller controller)
    {
        this.controller = controller;
        InitializeComponent();
        Search.TextChanged += (sender, change) => ShowFound();
        Types.SelectionChanged += (sender, change) => ShowFound();
    }

    public void Refresh()
    {
        if (controller.Wallpapers != wallpapers)
        {
            wallpapers = controller.Wallpapers;
            tiles = wallpapers.Select(wallpaper => new Tile(wallpaper)).ToList();
            ShowTiles();
        }
        ShowChosen();
        ShowNote();
    }

    private void ShowFound()
    {
        ShowTiles();
        ((ScrollViewer)Rows.Template.FindName("Viewer", Rows)).ScrollToTop();
    }

    private void ShowTiles()
    {
        if (columns == 0) return; // the page has no size yet
        string text = Search.Text.Trim();
        string type = (string)Types.SelectedValue;
        List<Tile> found = tiles.FindAll(tile => tile.Title.Contains(text, StringComparison.CurrentCultureIgnoreCase)
            && (type == "" || type == tile.Wallpaper.Type));
        Rows.ItemsSource = found.Chunk(columns).ToList();
        Count.Text = Texts.Get("count", found.Count);
        SearchHint.Visibility = VisibleWhen(Search.Text == "");
    }

    private void ShowChosen()
    {
        string fileInUse = controller.Current?.File ?? "";
        if (chosenFile == "") chosenFile = fileInUse;
        foreach (Tile tile in tiles) tile.Show(chosenFile, fileInUse);

        Tile? chosen = FindChosen();
        bool isInUse = chosen != null && chosen.HasFile(fileInUse);
        Bar.DataContext = chosen;
        ApplyButton.IsEnabled = chosen != null && !isInUse;
        if (isInUse) ApplyButton.Content = Texts.Get("inUse");
        else ApplyButton.Content = Texts.Get("apply");
        RemoveButton.Visibility = VisibleWhen(chosen != null && chosen.Wallpaper.IsPicture);
    }

    private void ShowNote()
    {
        string note = "";
        if (WallpaperEngine.FindRunning() == "") note = Texts.Get("engineHint");
        else if (controller.Settings.FollowDesktop) note = Texts.Get("followNote");
        Note.Text = note;
        NoteFrame.Visibility = VisibleWhen(note != "");
    }

    private static Visibility VisibleWhen(bool wanted)
    {
        if (wanted) return Visibility.Visible;
        return Visibility.Collapsed;
    }

    private Tile? FindChosen()
    {
        return tiles.Find(tile => tile.IsChosen);
    }

    // As many columns as fit. The tiles grow a little, so they fill the row.
    private void FitTiles(object sender, SizeChangedEventArgs size)
    {
        double width = Rows.ActualWidth - SystemParameters.VerticalScrollBarWidth;
        int fitting = Math.Max(1, (int)(width / (SmallestTile + Gap)));
        double tileWidth = Math.Floor(width / fitting) - Gap;
        Resources["TileWidth"] = tileWidth;
        Resources["PictureHeight"] = tileWidth - Edges;
        if (fitting == columns) return;
        columns = fitting;
        Rows.ItemTemplate = MakeRow(columns);
        ShowTiles();
    }

    // A row has one place for each column. When it scrolls away, it comes back as another row with the same parts,
    // because making new parts is too slow for smooth scrolling.
    private static DataTemplate MakeRow(int columns)
    {
        FrameworkElementFactory row = new(typeof(StackPanel));
        row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        for (int i = 0; i < columns; i++)
        {
            FrameworkElementFactory place = new(typeof(ContentPresenter));
            place.SetBinding(ContentPresenter.ContentProperty, new Binding("[" + i + "]"));
            row.AppendChild(place);
        }
        return new DataTemplate { VisualTree = row };
    }

    private void ChooseTile(object sender, RoutedEventArgs check)
    {
        Tile tile = (Tile)((FrameworkElement)sender).DataContext;
        chosenFile = tile.Wallpaper.File;
        ShowChosen();
    }

    private void ApplyChosen(object sender, RoutedEventArgs click)
    {
        Tile? chosen = FindChosen();
        if (chosen != null) controller.Use(chosen.Wallpaper);
    }

    private void AddPictures(object sender, RoutedEventArgs click)
    {
        OpenFileDialog dialog = new() { Filter = Texts.Get("picture") + "|*.jpg;*.jpeg;*.png", Multiselect = true };
        if (dialog.ShowDialog() != true) return;
        chosenFile = dialog.FileNames[0];
        controller.AddPictures(dialog.FileNames);
    }

    // Only from the library. The file stays where it is.
    private void RemoveChosen(object sender, RoutedEventArgs click)
    {
        string removed = chosenFile;
        chosenFile = "";
        controller.RemovePicture(removed);
    }
}
