namespace WeWallpaper;

// One row with a mark, a title and a smaller text. Styles.xaml draws it, with a check mark when it is good.
internal sealed record StatusLine(bool IsGood, string Title, string Text, string Mark = "–");
