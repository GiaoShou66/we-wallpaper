// Uses the window of the app through UI Automation, the way a screen reader does. It needs no mouse.
using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Automation;

namespace WeWallpaper;

internal sealed class AppWindow
{
    private readonly AutomationElement window;

    public AppWindow(nint handle)
    {
        window = AutomationElement.FromHandle(handle);
    }

    // 0 is the library, 1 the settings, 2 the status and 3 about.
    public void OpenPage(int number)
    {
        Condition isItem = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem);
        Select(window.FindAll(TreeScope.Descendants, isItem)[number]);
    }

    // The ids are the names of the controls in the XAML files.
    public void Press(string id)
    {
        Press(Find(AutomationElement.AutomationIdProperty, id));
    }

    // For a page with one button that has no name. The buttons of the title bar have another class.
    public void PressOnlyButton()
    {
        Press(Find(AutomationElement.ClassNameProperty, "Button"));
    }

    public void Switch(string id)
    {
        AutomationElement box = Find(AutomationElement.AutomationIdProperty, id);
        ((TogglePattern)box.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
    }

    public void MoveSlider(string id, double value)
    {
        AutomationElement slider = Find(AutomationElement.AutomationIdProperty, id);
        ((RangeValuePattern)slider.GetCurrentPattern(RangeValuePattern.Pattern)).SetValue(value);
    }

    public void Type(string id, string text)
    {
        AutomationElement box = Find(AutomationElement.AutomationIdProperty, id);
        ((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).SetValue(text);
    }

    public void ChooseTile(string title)
    {
        Select(Find(AutomationElement.ClassNameProperty, "RadioButton", title));
    }

    // For the menu in the tray.
    public System.Drawing.Point CentreOfItem(int number)
    {
        Condition isItem = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem);
        return Centre(window.FindAll(TreeScope.Descendants, isItem)[number]);
    }

    public System.Drawing.Point CentreOfControl(string id)
    {
        return Centre(Find(AutomationElement.AutomationIdProperty, id));
    }

    // A tile or a button with this text.
    public System.Drawing.Point CentreOfText(string className, string text)
    {
        return Centre(Find(AutomationElement.ClassNameProperty, className, text));
    }

    public string ReadText(string id)
    {
        AutomationElement box = Find(AutomationElement.AutomationIdProperty, id);
        return ((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).Current.Value;
    }

    public bool Shows(string id)
    {
        return window.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id)) != null;
    }

    // The types above the tiles are radio buttons too, so the chosen tile is the last one.
    public string ChosenTile()
    {
        Condition isChosen = new AndCondition(new PropertyCondition(AutomationElement.ClassNameProperty, "RadioButton"),
            new PropertyCondition(SelectionItemPattern.IsSelectedProperty, true));
        AutomationElementCollection chosen = window.FindAll(TreeScope.Descendants, isChosen);
        return chosen[chosen.Count - 1].Current.Name;
    }

    public static string FocusedControl()
    {
        return AutomationElement.FocusedElement.Current.AutomationId;
    }

    public int CountTexts(string start)
    {
        int count = 0;
        Condition isText = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text);
        foreach (AutomationElement text in window.FindAll(TreeScope.Descendants, isText))
        {
            if (text.Current.Name.StartsWith(start, StringComparison.Ordinal)) count++;
        }
        return count;
    }

    public void Close()
    {
        ((WindowPattern)window.GetCurrentPattern(WindowPattern.Pattern)).Close();
    }

    private static System.Drawing.Point Centre(AutomationElement element)
    {
        System.Windows.Rect place = element.Current.BoundingRectangle;
        return new System.Drawing.Point((int)(place.X + place.Width / 2), (int)(place.Y + place.Height / 2));
    }

    private static void Press(AutomationElement button)
    {
        ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }

    private static void Select(AutomationElement item)
    {
        ((SelectionItemPattern)item.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
    }

    // Waits a little, because a new page is not there at once.
    private AutomationElement Find(AutomationProperty property, string value, string? name = null)
    {
        Condition wanted = new PropertyCondition(property, value);
        if (name != null) wanted = new AndCondition(wanted, new PropertyCondition(AutomationElement.NameProperty, name));
        Stopwatch clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 5000)
        {
            AutomationElement? found = window.FindFirst(TreeScope.Descendants, wanted);
            if (found != null) return found;
            Thread.Sleep(50);
        }
        throw new InvalidOperationException("The window of the app does not show " + value + " " + name);
    }
}
