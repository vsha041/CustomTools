using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using NetClipboard.Core;
using NetClipboard.Services;
using static NetClipboard.Interop.NativeMethods;

namespace NetClipboard.Views;

/// <summary>
/// The clipboard history window opened with the hotkey. Enter pastes the selected clip with its formatting;
/// Shift+Enter or the row's "Plain text" button pastes it without formatting.
/// </summary>
public partial class PopupWindow : Window
{
    private const string KeyHelp = "Enter paste · Shift+Enter plain text · Del delete · F2 describe";

    private readonly App _app;
    private readonly Dictionary<long, ImageSource?> _thumbnails = [];
    private List<ClipItem> _all = [];
    private IntPtr _target;
    private bool _dialogOpen;
    private string? _message;
    private readonly OutsideClickWatcher _outsideClicks;
    private readonly DispatcherTimer _focusCheck = new() { Interval = TimeSpan.FromMilliseconds(300) };

    internal PopupWindow(App app)
    {
        _app = app;
        InitializeComponent();
        SourceInitialized += (_, _) => HwndSource.FromHwnd(Handle)?.AddHook(WndProc);

        // A click anywhere outside this app closes the popup, even if Windows never gave it focus.
        _outsideClicks = new OutsideClickWatcher(Dispatcher, () =>
        {
            if (IsVisible && !_dialogOpen)
            {
                Hide();
            }
        });
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                _outsideClicks.Start();
            }
            else
            {
                _outsideClicks.Stop();
                _focusCheck.Stop();
            }
        };
        _focusCheck.Tick += OnFocusCheck;
    }

    private IntPtr Handle => new WindowInteropHelper(this).EnsureHandle();

    /// <summary>
    /// Creates the window and lays it out once, off-screen and without taking focus, so that the first
    /// real open is as quick as the later ones.
    /// </summary>
    internal void Prewarm()
    {
        Reload(keepSelection: false);
        Left = -32000;
        Top = -32000;
        ShowActivated = false;
        Show();
        Hide();
        ShowActivated = true;
    }

    /// <summary>Opens the window next to <paramref name="anchor"/>; pasting will go to <paramref name="target"/>.</summary>
    /// <returns>How the window got focus, for the log.</returns>
    internal string ShowFor(IntPtr target, POINT anchor)
    {
        _target = target;

        // Show and take focus first, before any slower work. Windows only lets an app take focus
        // while the hotkey press is the latest input; once the user lets go of Ctrl that right is gone.
        WindowPlacement.PlaceNear(Handle, anchor);
        Show();
        var activation = TakeFocus();
        WindowPlacement.KeepOnScreen(Handle); // the size may change when the window lands on a monitor with another DPI

        _message = null;
        SearchBox.Text = string.Empty;
        Reload(keepSelection: false);
        SearchBox.Focus();
        _focusCheck.Stop();
        _focusCheck.Start();
        return activation;
    }

    /// <summary>
    /// Shortly after opening, checks that the popup still has focus. If another window took it back,
    /// logs which kind of window it was (class name only) and tries once more.
    /// </summary>
    private void OnFocusCheck(object? sender, EventArgs e)
    {
        _focusCheck.Stop();
        var foreground = GetForegroundWindow();
        if (!IsVisible || _dialogOpen || foreground == Handle)
        {
            return;
        }

        var takenBy = foreground == IntPtr.Zero ? "(none)" : GetClassNameOf(foreground);
        Log.Info($"Popup lost focus right after opening (now in front: window class '{takenBy}'); retry: {TakeFocus()}.");
    }

    /// <summary>Gives the popup focus; used when opening it and when the hotkey is pressed while it's open but not focused.</summary>
    internal string TakeFocus()
    {
        if (ForceForeground(Handle) && GetForegroundWindow() == Handle)
        {
            Activate();
            return "focused";
        }

        // Fallback: Windows refused. A harmless Alt press lifts its focus lock (the AutoHotkey approach).
        // The lone Alt that reaches this window is ignored in WndProc, so it doesn't open the window menu.
        var focused = SetForegroundWithAltNudge(Handle) && GetForegroundWindow() == Handle;
        Activate();
        return focused ? "focused after Alt fallback" : "NOT focused (Windows refused)";
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_SYSCOMMAND = 0x0112;
        const int SC_KEYMENU = 0xF100;
        if (msg == WM_SYSCOMMAND && (wParam.ToInt64() & 0xFFF0) == SC_KEYMENU && lParam == IntPtr.Zero)
        {
            handled = true; // Alt pressed on its own: this window has no menu to open
        }

        return IntPtr.Zero;
    }

    internal void RefreshIfVisible()
    {
        if (IsVisible)
        {
            Reload(keepSelection: true);
        }
    }

    private ClipItem? Selected => ClipList.SelectedItem as ClipItem;

    private void Reload(bool keepSelection)
    {
        var selectedId = keepSelection ? Selected?.Id : null;
        var clips = _app.Store.GetAll();
        var ids = clips.Select(c => c.Id).ToHashSet();
        foreach (var stale in _thumbnails.Keys.Where(id => !ids.Contains(id)).ToList())
        {
            _thumbnails.Remove(stale);
        }

        _all = clips.Select(c => new ClipItem(c, LoadThumbnail)).ToList();
        ApplyFilter(selectedId);
    }

    private ImageSource? LoadThumbnail(ClipSummary clip)
    {
        if (!_thumbnails.TryGetValue(clip.Id, out var image))
        {
            image = ThumbnailFactory.Load(clip.Thumbnail);
            _thumbnails[clip.Id] = image;
        }

        return image;
    }

    private void ApplyFilter(long? selectId)
    {
        List<ClipItem> visible;
        if (ClipSearch.TryCreateMatcher(SearchBox.Text, _app.Settings.SearchMode, out var matches, out var error))
        {
            visible = _all.Where(item => matches(item.Summary)).ToList();
            _message = null;
        }
        else
        {
            visible = [];
            _message = $"Invalid regular expression: {error}";
        }

        ClipList.ItemsSource = visible;
        var index = selectId is long id ? visible.FindIndex(item => item.Id == id) : -1;
        ClipList.SelectedIndex = visible.Count == 0 ? -1 : Math.Max(index, 0);
        if (ClipList.SelectedItem is not null)
        {
            ClipList.ScrollIntoView(ClipList.SelectedItem);
        }

        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var count = ClipList.Items.Count;
        var counts = count == _all.Count ? $"{count} clips" : $"{count} of {_all.Count} clips";
        StatusText.Text = _message ?? $"{counts} · {KeyHelp}";
    }

    private void ShowMessage(string message)
    {
        _message = message;
        UpdateStatus();
        _message = null;
    }

    private async void Paste(ClipItem? item, bool plainText)
    {
        if (item is null)
        {
            return;
        }

        if (plainText && !item.CanPastePlainText)
        {
            ShowMessage("This clip has no text, so it can't be pasted as plain text.");
            return;
        }

        await _app.PasteAsync(item.Summary, plainText, _target);
    }

    private void Delete(ClipItem? item)
    {
        if (item is null)
        {
            return;
        }

        var index = ClipList.SelectedIndex;
        _app.Store.Delete(item.Id);
        _all.Remove(item);
        ApplyFilter(null);
        if (ClipList.Items.Count > 0)
        {
            ClipList.SelectedIndex = Math.Min(index, ClipList.Items.Count - 1);
            ClipList.ScrollIntoView(ClipList.SelectedItem);
        }
    }

    private void EditDescription(ClipItem? item)
    {
        if (item is null)
        {
            return;
        }

        var dialog = new DescriptionWindow(item.Summary.Description) { Owner = this };
        _dialogOpen = true;
        try
        {
            if (dialog.ShowDialog() == true)
            {
                _app.Store.SetDescription(item.Id, dialog.Description);
                Reload(keepSelection: true);
            }
        }
        finally
        {
            _dialogOpen = false;
        }

        Activate();
        SearchBox.Focus();
    }

    private void MoveSelection(int delta)
    {
        var count = ClipList.Items.Count;
        if (count == 0)
        {
            return;
        }

        ClipList.SelectedIndex = Math.Clamp(ClipList.SelectedIndex + delta, 0, count - 1);
        ClipList.ScrollIntoView(ClipList.SelectedItem);
    }

    private int PageSize => Math.Max(1, (int)(ClipList.ActualHeight / 30));

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var inSearch = SearchBox.IsKeyboardFocusWithin;
        switch (e.Key)
        {
            case Key.Enter:
                Paste(Selected, plainText: Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                e.Handled = true;
                break;
            case Key.Escape:
                if (SearchBox.Text.Length > 0)
                {
                    SearchBox.Clear();
                }
                else
                {
                    Hide();
                }

                e.Handled = true;
                break;
            case Key.Down when inSearch:
                MoveSelection(1);
                e.Handled = true;
                break;
            case Key.Up when inSearch:
                MoveSelection(-1);
                e.Handled = true;
                break;
            case Key.PageDown when inSearch:
                MoveSelection(PageSize);
                e.Handled = true;
                break;
            case Key.PageUp when inSearch:
                MoveSelection(-PageSize);
                e.Handled = true;
                break;
            case Key.Delete when !inSearch || SearchBox.Text.Length == 0:
                Delete(Selected);
                e.Handled = true;
                break;
            case Key.F2:
                EditDescription(Selected);
                e.Handled = true;
                break;
        }
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => ApplyFilter(null);

    // Typing while the list has focus goes into the search box.
    private void OnListTextInput(object sender, TextCompositionEventArgs e)
    {
        if (string.IsNullOrEmpty(e.Text) || char.IsControl(e.Text[0]))
        {
            return;
        }

        SearchBox.Focus();
        SearchBox.SelectedText = e.Text;
        SearchBox.CaretIndex = SearchBox.Text.Length;
        e.Handled = true;
    }

    private void OnItemDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && sender is ListBoxItem { DataContext: ClipItem item })
        {
            Paste(item, plainText: Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            e.Handled = true;
        }
    }

    private void OnPlainTextClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ClipItem item })
        {
            ClipList.SelectedItem = item;
            Paste(item, plainText: true);
        }
    }

    private void OnMenuPaste(object sender, RoutedEventArgs e) => Paste(ItemOf(sender), plainText: false);

    private void OnMenuPastePlain(object sender, RoutedEventArgs e) => Paste(ItemOf(sender), plainText: true);

    private void OnMenuDescribe(object sender, RoutedEventArgs e) => EditDescription(ItemOf(sender));

    private void OnMenuDelete(object sender, RoutedEventArgs e) => Delete(ItemOf(sender));

    private static ClipItem? ItemOf(object sender) => (sender as FrameworkElement)?.DataContext as ClipItem;

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (!_dialogOpen)
        {
            Hide();
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_app.IsExiting)
        {
            e.Cancel = true; // closing just hides it; the app keeps running in the tray
            Hide();
        }
    }
}
