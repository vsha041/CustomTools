using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Channels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;

namespace TextSearchV2;

public partial class MainWindow : Window
{
    private readonly string settingsPath;
    private Preferences prefs;
    private readonly ObservableCollection<Result> rows = [];
    private readonly DispatcherTimer pump = new() { Interval = TimeSpan.FromMilliseconds(60) };
    private readonly Stopwatch watch = new();
    private SearchRun? run;
    private Channel<Result>? pending;
    private bool active;
    private bool closing;
    private string state = "Ready";
    private CancellationTokenSource? previewStop;
    private readonly HitColorizer colors = new();
    private int current = -1;
    private List<Hit> hits = [];

    public MainWindow() : this(Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "TextSearchV2", "settings.json")) { }

    public MainWindow(string settingsFile)
    {
        settingsPath = settingsFile;
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        try { prefs = Preferences.Load(settingsPath); }
        catch (Exception e)
        {
            prefs = new();
            Status.Text = "Settings could not be loaded. " + e.Message;
        }
        NameMode.ItemsSource = new[] { "Wildcards", "Plain text", "Whole word", "Regex", "Boolean" };
        ContentMode.ItemsSource = new[] { "Plain text", "Whole word", "Regex", "Boolean" };
        Apply(prefs.History.FirstOrDefault() ?? new Query());
        Results.ItemsSource = rows;
        Viewer.TextArea.TextView.LineTransformers.Add(colors);
        Viewer.Options.EnableHyperlinks = false;
        Viewer.Options.EnableEmailHyperlinks = false;
        pump.Tick += (_, _) => Flush();
        UpdateWorkers();
        Loaded += (_, _) => { if (Roots.Text.Length == 0) Roots.Focus(); else ContentTerm.Focus(); };
    }

    private Query ReadCriteria() => new(Roots.Text, Names.Text, ContentTerm.Text, Exclusions.Text,
        (MatchMode)NameMode.SelectedIndex, (MatchMode)(ContentMode.SelectedIndex + 1),
        NameCase.IsChecked == true, ContentCase.IsChecked == true,
        Recursive.IsChecked == true, Scope.SelectedIndex == 1, FirstMatch.IsChecked == true);

    private void Apply(Query q)
    {
        Roots.Text = q.Roots;
        Names.Text = q.Names;
        ContentTerm.Text = q.Content;
        Exclusions.Text = q.Exclusions;
        NameMode.SelectedIndex = (int)q.NameMode;
        ContentMode.SelectedIndex = (int)q.ContentMode - 1;
        NameCase.IsChecked = q.NameCase;
        ContentCase.IsChecked = q.ContentCase;
        Recursive.IsChecked = q.Recursive;
        Scope.SelectedIndex = q.SameLine ? 1 : 0;
        FirstMatch.IsChecked = q.StopAfterFirstMatch;
    }

    private void ModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Scope != null) Scope.Visibility = ContentMode.SelectedIndex == 3 ? Visibility.Visible : Visibility.Collapsed;
        if (FirstMatch != null) FirstMatch.IsEnabled = ContentMode.SelectedIndex != 3;
    }

    private void UpdateWorkers() => WorkerInfo.Text = prefs.Workers == 1 ? "1 worker" : $"{prefs.Workers} workers";
    private void Alert(string message) => MessageBox.Show(this, message, "TextSearchV2", MessageBoxButton.OK, MessageBoxImage.Information);
    private void Save()
    {
        try { prefs.Save(settingsPath); }
        catch (Exception e) { Alert("Could not save settings. " + e.Message); }
    }

    private void SetActive(bool running)
    {
        active = running;
        Criteria.IsEnabled = Start.IsEnabled = !running;
        Pause.IsEnabled = Stop.IsEnabled = running;
        Pause.Content = "Pause";
        Details.IsEnabled = true;
        StatusLight.Fill = running ? Brushes.DodgerBlue : Brushes.SeaGreen;
    }

    private async void StartClick(object sender, RoutedEventArgs e)
    {
        if (active) return;
        SearchRun next;
        try { next = new SearchRun(ReadCriteria(), prefs.Workers); }
        catch (Exception ex) { Alert(ex.Message); return; }
        run?.Dispose();
        run = next;
        prefs.Remember(run.Query);
        Save();
        rows.Clear();
        Results.SelectedItem = null;
        EmptyResults.Visibility = Visibility.Visible;
        EmptyTitle.Text = "Searching…";
        EmptyHint.Text = "Results appear as files are found.";
        state = "Searching";
        SetActive(true);
        watch.Restart();
        // Backpressure keeps discovery from queuing an entire drive for the UI.
        pending = Channel.CreateBounded<Result>(new BoundedChannelOptions(2048) { SingleReader = true });
        pump.Start();
        Flush();
        try
        {
            await run.ExecuteAsync(pending.Writer.WriteAsync);
            while (pending.Reader.TryPeek(out _) && !closing)
            {
                Flush();
                await Dispatcher.Yield(DispatcherPriority.Background);
            }
            state = run.Cancelled ? "Stopped" : "Completed";
        }
        catch (Exception ex)
        {
            state = "Failed";
            if (!closing) Alert(ex.Message);
        }
        finally
        {
            pump.Stop();
            watch.Stop();
            if (closing) run.Dispose();
            else
            {
                SetActive(false);
                if (state != "Completed" || run.Errors > 0) StatusLight.Fill = Brushes.DarkOrange;
                EmptyTitle.Text = state == "Completed" ? "No matching files" : state;
                EmptyHint.Text = run.Errors == 0 && run.CloudSkipped == 0
                    ? "Check your criteria or search another folder." : "Some items were unavailable. See Details.";
                Flush();
                if (rows.Count > 0 && Results.SelectedItem is null) Results.SelectedIndex = 0;
            }
        }
    }

    private void Flush()
    {
        if (run is null || pending is null) return;
        for (int i = 0; i < 500 && pending.Reader.TryRead(out var item); i++) rows.Add(item);
        if (rows.Count != 0) EmptyResults.Visibility = Visibility.Collapsed;
        ResultsTitle.Text = $"Results   {rows.Count:N0}";
        Status.Text = $"{state}   •   {run.Checked:N0} checked   •   {run.Scanned:N0} read   •   {run.CloudSkipped:N0} cloud skipped   •   {run.Binary:N0} binary / unsupported   •   {run.Excluded:N0} excluded folders   •   {run.Links:N0} links skipped   •   {run.Errors:N0} errors";
        Status.ToolTip = Status.Text;
        Elapsed.Text = $"{watch.Elapsed.TotalSeconds:N2} s";
    }

    private void PauseClick(object sender, RoutedEventArgs e)
    {
        if (!active || run is null) return;
        if (run.Paused) { run.Resume(); state = "Searching"; Pause.Content = "Pause"; }
        else { run.Pause(); state = "Paused"; Pause.Content = "Resume"; }
        Flush();
    }

    private void StopClick(object sender, RoutedEventArgs e)
    {
        if (!active) return;
        Stop.IsEnabled = Pause.IsEnabled = false;
        state = "Stopping";
        run!.Cancel();
        Flush();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        closing = true;
        pump.Stop();
        previewStop?.Cancel();
        if (active) run?.Cancel(); else run?.Dispose();
    }

    private async void SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        previewStop?.Cancel();
        var row = Results.SelectedItem as Result;
        Copy.IsEnabled = row != null;
        OpenEditor.IsEnabled = false;
        Prev.IsEnabled = Next.IsEnabled = false;
        FileTitle.Text = row?.Name ?? "Preview";
        FileTitle.ToolTip = row?.Path;
        Notice.Visibility = Visibility.Collapsed;
        HitInfo.Text = "";
        current = -1;
        hits = [];
        colors.Reset(hits);
        Viewer.SyntaxHighlighting = null;
        Viewer.Text = "";
        EmptyViewer.Visibility = Visibility.Visible;
        PreviewHint.Text = row is null ? "Select a file to preview its contents." : "Loading…";
        if (row is null || run is null) return;
        var query = run.Content;
        var sameLine = run.SameLine;
        using var source = new CancellationTokenSource();
        previewStop = source;
        try
        {
            var preview = await Task.Run(() => TextSearch.Load(row.Path, query, sameLine, source.Token));
            if (source.IsCancellationRequested) return;
            EmptyViewer.Visibility = Visibility.Collapsed;
            OpenEditor.IsEnabled = preview.Availability == FileAvailability.Local;
            if (preview.Notice.Length > 0)
            {
                Notice.Text = preview.Notice;
                Notice.Visibility = Visibility.Visible;
            }
            if (preview.Availability != FileAvailability.Local) return;
            hits = preview.Hits;
            colors.Reset(hits);
            Viewer.SyntaxHighlighting = HighlightingManager.Instance.GetDefinitionByExtension(Path.GetExtension(row.Name).ToLowerInvariant());
            Viewer.Text = preview.Text;
            Viewer.ScrollToHome();
            if (hits.Count > 0)
            {
                Prev.IsEnabled = Next.IsEnabled = true;
                Navigate(1);
            }
            else HitInfo.Text = query == null ? "" : "0 hits";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!source.IsCancellationRequested)
            {
                PreviewHint.Text = "Preview unavailable";
                Notice.Text = ex.Message;
                Notice.Visibility = Visibility.Visible;
            }
        }
        finally { if (previewStop == source) previewStop = null; }
    }

    private void Navigate(int direction)
    {
        if (hits.Count == 0) return;
        current = (current + direction + hits.Count) % hits.Count;
        var target = hits[current];
        colors.Active = target;
        Viewer.TextArea.Caret.Offset = Viewer.Document.GetOffset(target.Line, target.Column);
        Viewer.TextArea.TextView.Redraw();
        Viewer.ScrollTo(target.Line, target.Column);
        HitInfo.Text = $"{current + 1:N0} / {hits.Count:N0}";
    }

    private void NextClick(object sender, RoutedEventArgs e) => Navigate(1);
    private void PrevClick(object sender, RoutedEventArgs e) => Navigate(-1);

    private void CopyClick(object sender, RoutedEventArgs e)
    {
        if (Results.SelectedItem is not Result row) return;
        try { Clipboard.SetText(row.Path); }
        catch (Exception ex) { Alert(ex.Message); }
    }

    private void ResultDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(Results, source) is DataGridRow)
            EditorClick(sender, e);
    }

    private void EditorClick(object sender, RoutedEventArgs e)
    {
        if (Results.SelectedItem is not Result row) return;
        try
        {
            if (!File.Exists(row.Path)) throw new FileNotFoundException("File is no longer available.");
            if (!CanOpenSelectedFile(row)) return;
            if (!File.Exists(prefs.Editor))
            {
                if (!EditSettings() || !CanOpenSelectedFile(row)) return;
            }
            var caret = Viewer.TextArea.Caret;
            Process.Start(prefs.EditorCommand(row.Path, caret.Line, caret.Column))?.Dispose();
        }
        catch (Exception ex) { Alert(ex.Message); }
    }

    private bool CanOpenSelectedFile(Result row)
    {
        // Covers double-click, the menu and Ctrl+Enter even if the preview is still loading.
        var availability = FileAccessPolicy.Inspect(row.Path);
        if (availability == FileAvailability.Local) return true;
        OpenEditor.IsEnabled = false;
        Notice.Text = FileAccessPolicy.Notice(availability);
        Notice.Visibility = Visibility.Visible;
        return false;
    }

    private void ExploreClick(object sender, RoutedEventArgs e)
    {
        if (Results.SelectedItem is not Result row) return;
        try { Process.Start("explorer.exe", $"/select,\"{row.Path}\"")?.Dispose(); }
        catch (Exception ex) { Alert(ex.Message); }
    }

    private void Shortcut(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F3) Navigate(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1);
        else if (e.Key == Key.Escape && active) StopClick(sender, e);
        else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) EditorClick(sender, e);
        else if (e.Key == Key.F1) HelpClick(sender, e);
        else if (e.Key == Key.F5 || (e.Key == Key.Enter && Keyboard.FocusedElement is TextBox && Criteria.IsKeyboardFocusWithin))
            StartClick(sender, e);
        else return;
        e.Handled = true;
    }
}

internal sealed class HitColorizer : DocumentColorizingTransformer
{
    private ILookup<int, Hit> lines = Array.Empty<Hit>().ToLookup(h => h.Line);
    public Hit Active { get; set; }
    public void Reset(IEnumerable<Hit> hits)
    {
        lines = hits.ToLookup(h => h.Line);
        Active = default;
    }
    protected override void ColorizeLine(DocumentLine line)
    {
        if (Active.Line == line.LineNumber && line.Length != 0)
            ChangeLinePart(line.Offset, line.EndOffset, el => el.TextRunProperties.SetBackgroundBrush(Brushes.LemonChiffon));
        foreach (var hit in lines[line.LineNumber])
        {
            int start = line.Offset + hit.Column - 1;
            if (hit.Length == 0 || start + hit.Length > line.EndOffset) continue;
            ChangeLinePart(start, start + hit.Length, el =>
            {
                el.TextRunProperties.SetBackgroundBrush(hit == Active ? Brushes.Aquamarine : Brushes.Gold);
                el.TextRunProperties.SetForegroundBrush(Brushes.Black);
            });
        }
    }
}
