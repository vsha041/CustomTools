using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

namespace TextSearchV2;

public partial class MainWindow
{
    private void BrowseClick(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog { Multiselect = true, Title = "Choose one or more search folders" };
        var first = Expression.Parts(Roots.Text).FirstOrDefault();
        if (Directory.Exists(first)) picker.InitialDirectory = first;
        if (picker.ShowDialog(this) == true) Roots.Text = string.Join("; ", picker.FolderNames);
    }

    private void ResetClick(object sender, RoutedEventArgs e) => Apply(new Query());

    private static MenuItem Item(string label, Action click, bool enabled = true)
    {
        var item = new MenuItem { Header = new TextBlock { Text = label, MaxWidth = 620, TextTrimming = TextTrimming.CharacterEllipsis },
            IsEnabled = enabled, ToolTip = label };
        item.Click += (_, _) => click();
        return item;
    }

    private static ContextMenu Menu(object sender) => new()
    {
        PlacementTarget = (UIElement)sender, Placement = PlacementMode.Bottom
    };

    private void HistoryClick(object sender, RoutedEventArgs e)
    {
        var menu = Menu(sender);
        foreach (var q in prefs.History)
            menu.Items.Add(Item($"{q.Names}   {q.Content}   —   {q.Roots}", () => Apply(q), !active));
        if (prefs.History.Count > 0) menu.Items.Add(new Separator());
        menu.Items.Add(Item("Clear history", () => { prefs.History.Clear(); Save(); }, prefs.History.Count != 0));
        menu.IsOpen = true;
    }

    private void FavoritesClick(object sender, RoutedEventArgs e) =>
        SavedMenu(sender, prefs.Favorites, "favorite", ReadCriteria(), Apply);

    private void FiltersClick(object sender, RoutedEventArgs e) =>
        SavedMenu(sender, prefs.Filters, "filter", Exclusions.Text, text => Exclusions.Text = text);

    private void SavedMenu<T>(object sender, SortedDictionary<string, T> saved, string kind, T value, Action<T> apply)
    {
        var menu = Menu(sender);
        menu.Items.Add(Item($"Save current {kind}…", () =>
        {
            var name = new TextBox { MaxLength = 80 };
            var panel = new StackPanel();
            panel.Children.Add(LabelFor("Name"));
            panel.Children.Add(name);
            var dialog = Dialog("Save " + kind, panel, 400);
            dialog.Loaded += (_, _) => name.Focus();
            Buttons(panel, dialog, () =>
            {
                var key = name.Text.Trim();
                if (key.Length == 0) return "Enter a name.";
                if (saved.ContainsKey(key) && MessageBox.Show(dialog, $"Replace “{key}”?", "Confirm",
                    MessageBoxButton.YesNo) != MessageBoxResult.Yes) return "";
                saved[key] = value;
                Save();
                return null;
            });
            dialog.ShowDialog();
        }, !active && (value is not string str || !string.IsNullOrWhiteSpace(str))));
        if (saved.Count > 0)
        {
            menu.Items.Add(new Separator());
            var remove = new MenuItem { Header = "Remove…" };
            foreach (var (key, entry) in saved)
            {
                var item = Item(key, () => apply(entry), !active);
                item.ToolTip = entry?.ToString();
                menu.Items.Add(item);
                remove.Items.Add(Item(key, () => { saved.Remove(key); Save(); }));
            }
            menu.Items.Add(new Separator());
            menu.Items.Add(remove);
        }
        menu.IsOpen = true;
    }

    private Window Dialog(string title, StackPanel panel, int width)
    {
        panel.Margin = new Thickness(20, 12, 20, 18);
        return new Window { Owner = this, Title = title, Width = width, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.Height, Content = panel,
            Background = Brushes.White, FontSize = 13, Foreground = Foreground, ShowInTaskbar = false };
    }

    private static TextBlock LabelFor(string label) => new() { Text = label, FontWeight = FontWeights.SemiBold,
        Margin = new Thickness(0, 9, 0, 6), TextWrapping = TextWrapping.Wrap };

    private void Buttons(StackPanel panel, Window window, Func<string?> validate)
    {
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0) };
        var save = new Button { Content = "Save", Style = (Style)FindResource("Primary"), IsDefault = true,
            Margin = new Thickness(8, 0, 0, 0), MinWidth = 80 };
        save.Click += (_, _) =>
        {
            var message = validate();
            if (message == null) window.DialogResult = true;
            else if (message.Length > 0) MessageBox.Show(window, message, window.Title);
        };
        footer.Children.Add(new Button { Content = "Cancel", IsCancel = true });
        footer.Children.Add(save);
        panel.Children.Add(footer);
    }

    private void SettingsClick(object sender, RoutedEventArgs e) => EditSettings();

    private bool EditSettings()
    {
        var panel = new StackPanel();
        var dialog = Dialog("Settings", panel, 570);
        var workers = new TextBox { Text = prefs.Workers.ToString(), MaxLength = 2, Width = 68, HorizontalAlignment = HorizontalAlignment.Left };
        var editor = new TextBox { Text = prefs.Editor };
        var args = new TextBox { Text = prefs.Arguments };
        var browse = new Button { Content = "Browse…", Margin = new Thickness(8, 0, 0, 0) };
        var path = new DockPanel();
        DockPanel.SetDock(browse, Dock.Right);
        path.Children.Add(browse);
        path.Children.Add(editor);
        browse.Click += (_, _) =>
        {
            var picker = new OpenFileDialog { Filter = "Applications (*.exe)|*.exe" };
            if (picker.ShowDialog(dialog) == true) editor.Text = picker.FileName;
        };
        panel.Children.Add(LabelFor("Concurrent file-search workers (1–64)"));
        panel.Children.Add(workers);
        panel.Children.Add(new TextBlock { Text = "Applies to the next search. Windows schedules the workers.", Margin = new Thickness(0, 5, 0, 4) });
        panel.Children.Add(LabelFor("External editor executable"));
        panel.Children.Add(path);
        panel.Children.Add(LabelFor("Arguments"));
        panel.Children.Add(args);
        panel.Children.Add(new TextBlock { Text = "VS Code     --goto \"{file}:{line}:{column}\"\nNotepad++     -n{line} -c{column} \"{file}\"\nOther editors     \"{file}\"",
            Margin = new Thickness(0, 8, 0, 0), LineHeight = 20, Foreground = (Brush)FindResource("Dim") });
        Buttons(panel, dialog, () =>
        {
            if (!int.TryParse(workers.Text, out int n) || n is < 1 or > 64) return "Enter a worker count from 1 to 64.";
            var exe = editor.Text.Trim().Trim('"');
            if (exe.Length > 0 && (!File.Exists(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
                return "Select a valid editor .exe file.";
            if (!args.Text.Contains("{file}")) return "Include {file} in the arguments.";
            prefs.Workers = n;
            prefs.Editor = exe;
            prefs.Arguments = args.Text;
            UpdateWorkers();
            Save();
            return null;
        });
        return dialog.ShowDialog() == true;
    }

    private void Info(string title, string text)
    {
        var panel = new StackPanel();
        var dialog = Dialog(title, panel, 680);
        panel.Children.Add(new TextBox { Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
            BorderThickness = new Thickness(0), MaxHeight = Math.Min(SystemParameters.WorkArea.Height * .65, 550),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 6, 4, 10) });
        panel.Children.Add(new Button { Content = "Close", IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 84 });
        dialog.ShowDialog();
    }

    private void DetailsClick(object sender, RoutedEventArgs e)
    {
        if (run == null) return;
        var q = run.Query;
        Info("Search details", $"{Status.Text}\n\nLook in     {q.Roots}\nFile name     {q.Names}  ({q.NameMode})\nContaining text     {q.Content}  ({q.ContentMode})\nExclude folders     {q.Exclusions}\n\n" +
            $"Cloud files skipped during content search: {run.CloudSkipped:N0}\n" +
            "Online-only files can match by name. Content search, preview and editor launch require local data. " +
            "Listing synced folders can retrieve names and metadata. Junctions and symbolic links are skipped. " +
              (run.FirstOnly ? "First match per file (1+). Later binary data may go undetected." :
                  "Binary or unsupported content is skipped only when searching text.") + "\n\nErrors (first 100)\n" +
            (run.Errors == 0 ? "None" : string.Join("\n", run.Issues)));
    }

    private void HelpClick(object sender, RoutedEventArgs e) => Info("Search help", """
        FILE NAME
        *.cs;*.xaml;!*.g.cs    Include C# and XAML files except generated C#.
        Wildcards match the full name. * matches any sequence and ? matches one character. Prefix an exclusion with ! or NOT: in each mask.

        CONTAINING TEXT
        Leave blank for filename-only searches. Plain text matches substrings, Whole word uses word boundaries, and .NET regex runs on each line.
        Stop after first match shows 1+ per file and can miss later binary data. Uncheck for exact counts. Boolean searches and previews always scan fully.
        Boolean example    ("invalid operation" OR exception) AND NOT debug
        Operators are uppercase. Adjacent terms imply AND. Whole file permits terms on different lines. Same line requires the complete expression on a line. Negative-only matches may have zero hits.

        LOCATIONS AND EXCLUSIONS
        Separate search roots and excluded folder patterns with semicolons.
        .git;bin;obj;build*    Skip matching folders at any level, case-insensitively.
        *onedrive*;*one drive*;*one - drive*    Skip folder paths containing these names.
        Saved filters store the exclusion field. Favorites store all criteria.

        CLOUD FILES
        Online-only files can match by name. Content search, preview and Open in editor require a local copy.
        The cloud skipped count covers content searches only. Listing synced folders can retrieve metadata.

        KEYBOARD
        Enter or F5    Search                 Esc    Stop
        F3 / Shift+F3    Next / previous hit
        Ctrl+Enter    Open in editor at the caret
        Double-click a result to open it. Right-click for file actions.
        """);
}
