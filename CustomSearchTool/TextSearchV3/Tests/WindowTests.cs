using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit;
using NUnit.Framework;

namespace TextSearchV3.Tests;

[SingleThreaded, Apartment(ApartmentState.STA), NonParallelizable]
public class WindowTests
{
    private App app = null!;
    private MainWindow window = null!;
    private string root = null!;
    private SynchronizationContext? prior;
    private string Settings => Path.Combine(root, "prefs.json");
    private DataGrid Grid => Find<DataGrid>("Results");
    private TextEditor Editor => Find<TextEditor>("Viewer");
    private bool Complete => Find<Button>("Start").IsEnabled;

    [OneTimeSetUp]
    public void StartDesktop()
    {
        app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.InitializeComponent();
    }

    [OneTimeTearDown]
    public void StopDesktop() => app.Shutdown();

    [SetUp]
    public void Prepare()
    {
        root = Directory.CreateTempSubdirectory("TextSearchV3Window-").FullName;
        prior = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
        new Preferences { Editor = "" }.Save(Settings);
    }

    private void Show()
    {
        window = new MainWindow(Settings)
        {
            ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000, Top = -10000, Width = 1080, Height = 660
        };
        window.Show();
    }

    [TearDown]
    public void Close()
    {
        try { window?.Close(); }
        finally
        {
            window = null!;
            SynchronizationContext.SetSynchronizationContext(prior);
            Directory.Delete(root, true);
        }
    }

    private T Find<T>(string name) where T : class => (T)window.FindName(name);
    private void Press(string name) => Find<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private void WaitUntil(Func<bool> ready)
    {
        var timer = Stopwatch.StartNew();
        while (!ready() && timer.Elapsed < TimeSpan.FromSeconds(20))
        {
            window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
            Thread.Sleep(10);
        }
        Assert.That(ready(), Is.True, Find<TextBlock>("Status").Text);
    }

    private void Search(string term = "needle")
    {
        Find<TextBox>("Roots").Text = root;
        Find<TextBox>("Names").Text = "*.cs";
        Find<TextBox>("ContentTerm").Text = term;
        Press("Start");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void SearchTabOrder(bool boolean)
    {
        Show();
        Find<ComboBox>("ContentMode").SelectedIndex = boolean ? 3 : 0;
        window.UpdateLayout();
        var buttons = Find<Panel>("Criteria").Children.OfType<Button>();
        Button ButtonWith(string label) => buttons.Single(b => b.Content as string == label);
        var order = new List<Control>
        {
            Find<TextBox>("Names"), Find<TextBox>("ContentTerm"), Find<TextBox>("Roots"), Find<TextBox>("Exclusions"),
            Find<ComboBox>("NameMode"), Find<ComboBox>("ContentMode"), ButtonWith("Browse folders…"), ButtonWith("Saved filters ▾"),
            Find<CheckBox>("NameCase"), Find<CheckBox>("ContentCase"), Find<CheckBox>("Recursive")
        };
        if (!boolean) order.Add(Find<CheckBox>("FirstMatch"));
        order.Add(ButtonWith("Reset criteria"));
        if (boolean) order.Add(Find<ComboBox>("Scope"));
        order.Add(Find<Button>("Start"));

        order[0].Focus();
        foreach (var direction in new[] { FocusNavigationDirection.Next, FocusNavigationDirection.Previous })
        {
            for (int i = 1; i < order.Count; i++)
            {
                order[i - 1].MoveFocus(new TraversalRequest(direction));
                Assert.That(order[i].IsKeyboardFocusWithin, Is.True,
                    $"{direction} from {order[i - 1]} should reach {order[i]}, got {Keyboard.FocusedElement}");
            }
            order.Reverse();
        }
    }

    [Test]
    public void ResetRestoresFirstMatch()
    {
        Show();
        Find<CheckBox>("FirstMatch").IsChecked = false;
        var reset = Find<Panel>("Criteria").Children.OfType<Button>()
            .Single(b => b.Content as string == "Reset criteria");
        reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.That(Find<CheckBox>("FirstMatch").IsChecked, Is.True);
    }

    [TestCase("{")]
    [TestCase("""{"History":[null]}""")]
    [TestCase("""{"History":[{"NameMode":99}]}""")]
    public void DamagedSettingsUseDefaults(string json)
    {
        File.WriteAllText(Settings, json);
        Show();
        Assert.That(Find<TextBlock>("Status").Text, Does.StartWith("Settings could not be loaded."));
        Assert.That(Find<TextBlock>("WorkerInfo").Text, Is.EqualTo("2 workers"));
        Assert.That(Find<ComboBox>("NameMode").SelectedIndex, Is.Zero);
        Assert.That(Find<CheckBox>("FirstMatch").IsChecked, Is.True);
        Assert.That(File.ReadAllText(Settings), Is.EqualTo(json));
    }

    [Test]
    public void NewSearchAfterStopHasNoStaleRows()
    {
        Show();
        for (int i = 0; i < 100; i++) File.WriteAllText(Path.Combine(root, $"{i}.cs"), "old");
        File.WriteAllText(Path.Combine(root, "new.cs"), "new");
        Search("old");
        Press("Stop");
        WaitUntil(() => Complete);
        Assert.That(Find<TextBlock>("Status").Text, Does.StartWith("Stopped"));
        Search("new");
        WaitUntil(() => Complete && Editor.Text == "new");
        Assert.That(Grid.Items.Cast<Result>().Select(r => r.Name), Is.EqualTo(new[] { "new.cs" }));
    }

    [Test]
    public void RapidSelectionsKeepLastPreview()
    {
        Show();
        File.WriteAllText(Path.Combine(root, "large.cs"), new string('x', 512 * 1024) + "\nneedle");
        File.WriteAllText(Path.Combine(root, "last.cs"), "needle final");
        Search();
        WaitUntil(() => Complete && Find<Button>("Next").IsEnabled);
        var large = Grid.Items.Cast<Result>().Single(r => r.Name == "large.cs");
        var last = Grid.Items.Cast<Result>().Single(r => r.Name == "last.cs");
        for (int i = 0; i < 5; ++i)
        {
            Grid.SelectedItem = large;
            Grid.SelectedItem = last;
        }
        WaitUntil(() => Editor.Text == "needle final" && Find<Button>("Next").IsEnabled);
        window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
        Assert.That(Find<TextBlock>("FileTitle").Text, Is.EqualTo("last.cs"));
        Assert.That(Editor.Text, Is.EqualTo("needle final"));
        Assert.That(Find<TextBlock>("HitInfo").Text, Is.EqualTo("1 / 1"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ReselectAfterFileChange(bool deleted)
    {
        Show();
        string path = Path.Combine(root, "entry.cs");
        File.WriteAllText(path, "needle");
        Search();
        WaitUntil(() => Complete && Find<Button>("Next").IsEnabled);
        Grid.SelectedItem = null;
        if (deleted) File.Delete(path);
        else File.WriteAllText(path, "changed");
        Grid.SelectedIndex = 0;
        WaitUntil(() => Find<TextBlock>("Notice").Visibility == Visibility.Visible);
        Assert.That(Find<Button>("Next").IsEnabled, Is.False);
        Assert.That(Editor.Text, Is.EqualTo(deleted ? "" : "changed"));
        if (deleted)
        {
            Assert.That(Find<Button>("OpenEditor").IsEnabled, Is.False);
            Assert.That(Find<TextBlock>("PreviewHint").Text, Is.EqualTo("Preview unavailable"));
        }
        else Assert.That(Find<TextBlock>("Notice").Text, Does.Contain("no longer matches"));
    }

    [Test]
    public void ResultsExceedUiChannelCapacity()
    {
        Show();
        var expected = Enumerable.Range(0, 2100).Select(i => $"{i}.cs").ToArray();
        foreach (var name in expected) File.WriteAllText(Path.Combine(root, name), "ok");
        Search("");
        WaitUntil(() => Complete && Editor.Text == "ok");
        Assert.That(Grid.Items.Cast<Result>().Select(r => r.Name), Is.EquivalentTo(expected));
    }

    [Test]
    public void RealWindowSearchAndNavigation()
    {
        Show();
        File.WriteAllText(Path.Combine(root, "MessageWindow.cs"),
            "using System;\n\npublic class MessageWindow\n{\n    public void Open()\n    {\n        throw new InvalidOperationException();\n    }\n\n    // Another exception\n}\n");
        File.WriteAllText(Path.Combine(root, "Other.txt"), "exception");
        Find<TextBox>("Roots").Text = root;
        Find<TextBox>("Names").Text = "*.cs";
        Find<TextBox>("ContentTerm").Text = "exception";
        var firstMatch = Find<CheckBox>("FirstMatch");
        Assert.That(firstMatch.IsChecked, Is.True);
        Press("Start");
        var grid = Find<DataGrid>("Results");
        var viewer = Find<TextEditor>("Viewer");
        WaitUntil(() => Find<Button>("Start").IsEnabled && Find<Button>("Next").IsEnabled);
        Assert.That(grid.Items.Count, Is.EqualTo(1));
        Assert.That(((Result)grid.Items[0]).HitsDisplay, Is.EqualTo("1+"));
        Assert.That(Find<TextBlock>("HitInfo").Text, Is.EqualTo("1 / 2"), Find<TextBlock>("Notice").Text);
        Assert.That(viewer.IsReadOnly, Is.True);
        Assert.That(viewer.SyntaxHighlighting, Is.Not.Null);
        Assert.That(viewer.TextArea.Caret.Line, Is.EqualTo(7));
        Press("Next");
        Assert.That(viewer.TextArea.Caret.Line, Is.EqualTo(10));
        Press("Next");
        Assert.That(viewer.TextArea.Caret.Line, Is.EqualTo(7));
        Press("Prev");
        Assert.That(viewer.TextArea.Caret.Line, Is.EqualTo(10));
        Press("Prev");
        window.UpdateLayout();
        if (Environment.GetEnvironmentVariable("TEXTSEARCH_TEST_IMAGE") is string output)
        {
            var content = (FrameworkElement)window.Content;
            var bitmap = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(output);
            encoder.Save(stream);
        }
        var mode = Find<ComboBox>("ContentMode");
        mode.SelectedIndex = 3;
        Assert.That(firstMatch.IsEnabled, Is.False);
        mode.SelectedIndex = 0;
        Assert.That(firstMatch.IsEnabled, Is.True);
        firstMatch.IsChecked = false;
        Press("Start");
        WaitUntil(() => Find<Button>("Start").IsEnabled && Find<Button>("Next").IsEnabled);
        Assert.That(((Result)grid.Items[0]).HitsDisplay, Is.EqualTo("2"));
        Assert.That(Preferences.Load(Path.Combine(root, "prefs.json")).History[0].StopAfterFirstMatch, Is.False);
        firstMatch.IsChecked = true;
        var sample = Path.Combine(root, "MessageWindow.cs");
        File.SetAttributes(sample, FileAttributes.Offline);
        try
        {
            // A previously local selection must be checked again on editor launch.
            Assert.That(FileAccessPolicy.Inspect(sample), Is.EqualTo(FileAvailability.OnlineOnly));
            Press("OpenEditor");
            Assert.That(Find<Button>("OpenEditor").IsEnabled, Is.False);
            Assert.That(Find<TextBlock>("Notice").Text, Does.Contain("Online-only"));
            Find<TextBox>("ContentTerm").Clear();
            Press("Start");
            WaitUntil(() => Find<Button>("Start").IsEnabled &&
                Find<TextBlock>("Notice").Visibility == Visibility.Visible);
            Assert.That(grid.Items.Count, Is.EqualTo(1));
            Assert.That(viewer.Text, Is.Empty);
            Assert.That(Find<TextBlock>("Notice").Text, Does.Contain("Online-only"));
            Assert.That(Find<Button>("OpenEditor").IsEnabled, Is.False);
            Assert.That(Find<Button>("Next").IsEnabled, Is.False);
            Assert.That(Find<TextBlock>("Status").Text, Does.Contain("0 cloud skipped"));
            Find<TextBox>("ContentTerm").Text = "exception";
            Press("Start");
            WaitUntil(() => Find<Button>("Start").IsEnabled);
            Assert.That(grid.Items.Count, Is.Zero);
            Assert.That(Find<TextBlock>("Status").Text, Does.Contain("1 cloud skipped"));
        }
        finally { File.SetAttributes(sample, FileAttributes.Normal); }
        Press("Start");
        WaitUntil(() => Find<Button>("Start").IsEnabled && Find<Button>("Next").IsEnabled);
        Assert.That(Find<Button>("OpenEditor").IsEnabled, Is.True);
        Assert.That(Find<TextBlock>("Notice").Visibility, Is.EqualTo(Visibility.Collapsed));
    }
}
