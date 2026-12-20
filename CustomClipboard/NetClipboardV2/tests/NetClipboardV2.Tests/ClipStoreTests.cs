using NetClipboardV2.Core;
using Microsoft.Data.Sqlite;

namespace NetClipboardV2.Tests;

public class ClipStoreTests
{
    private string _directory = null!;
    private ManualTimeProvider _time = null!;
    private ClipStore _store = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), "NetClipboardV2Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        _store = new ClipStore(Path.Combine(_directory, "clips.db"), _time);
        _store.Initialize();
    }

    [TearDown]
    public void TearDown()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    [Test]
    public void Initialize_CanRunTwice()
    {
        _store.Initialize();

        Assert.That(_store.Count(), Is.Zero);
    }

    [Test]
    public void Add_SavesFormatsInOrderAndSummary()
    {
        var formats = new[] { TestData.Rtf(@"{\rtf1 hi}"), TestData.UnicodeText("hi"), TestData.AnsiText("hi") };

        var result = _store.Add(formats);

        Assert.That(result.IsNew, Is.True);
        var saved = _store.GetFormats(result.Id);
        Assert.That(saved.Select(f => f.Format), Is.EqualTo(formats.Select(f => f.Format)));
        Assert.That(saved[0].Data, Is.EqualTo(formats[0].Data));

        var clip = _store.Get(result.Id)!;
        Assert.Multiple(() =>
        {
            Assert.That(clip.Kind, Is.EqualTo(ClipKind.Text));
            Assert.That(clip.Text, Is.EqualTo("hi"));
            Assert.That(clip.CreatedUtc, Is.EqualTo(_time.Now));
        });
    }

    [Test]
    public void Add_ImageStoresSizeAndThumbnail()
    {
        var id = _store.Add([TestData.Png(800, 600)], thumbnail: [1, 2, 3]).Id;

        var clip = _store.Get(id)!;
        Assert.Multiple(() =>
        {
            Assert.That(clip.Kind, Is.EqualTo(ClipKind.Image));
            Assert.That((clip.ImageWidth, clip.ImageHeight), Is.EqualTo((800, 600)));
            Assert.That(clip.Thumbnail, Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(clip.Text, Is.Null);
        });
    }

    [Test]
    public void GetAll_ReportsWhetherClipHasOtherFormats()
    {
        var plain = _store.Add([TestData.UnicodeText("plain"), TestData.AnsiText("plain")]).Id;
        var rich = _store.Add([TestData.Rtf(@"{\rtf1 rich}"), TestData.UnicodeText("rich")]).Id;
        var image = _store.Add([TestData.Png(5, 5)]).Id;

        var clips = _store.GetAll().ToDictionary(c => c.Id);
        Assert.Multiple(() =>
        {
            Assert.That(clips[plain].HasOtherFormats, Is.False);
            Assert.That(clips[rich].HasOtherFormats, Is.True);
            Assert.That(clips[image].HasOtherFormats, Is.True);
            Assert.That(_store.Get(rich)!.HasOtherFormats, Is.True);
        });
    }

    [Test]
    public void Add_NewestIsFirst()
    {
        var first = _store.Add([TestData.UnicodeText("one")]).Id;
        var second = _store.Add([TestData.UnicodeText("two")]).Id;

        Assert.That(_store.GetAll().Select(c => c.Id), Is.EqualTo(new[] { second, first }));
    }

    [Test]
    public void Add_DuplicateMovesExistingToTopWithoutNewRow()
    {
        var first = _store.Add([TestData.UnicodeText("one")]).Id;
        _store.Add([TestData.UnicodeText("two")]);
        _time.Advance(TimeSpan.FromMinutes(5));

        var again = _store.Add([TestData.UnicodeText("one")]);

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.EqualTo(new AddResult(first, IsNew: false)));
            Assert.That(_store.Count(), Is.EqualTo(2));
            Assert.That(_store.GetAll()[0].Id, Is.EqualTo(first));
            Assert.That(_store.Get(first)!.LastUsedUtc, Is.EqualTo(_time.Now));
        });
    }

    [Test]
    public void Add_RejectsEmptyFormats()
    {
        Assert.That(() => _store.Add([]), Throws.ArgumentException);
    }

    [Test]
    public void MoveToTop_ReordersAndUpdatesLastUsed()
    {
        var first = _store.Add([TestData.UnicodeText("one")]).Id;
        _store.Add([TestData.UnicodeText("two")]);
        _time.Advance(TimeSpan.FromHours(1));

        _store.MoveToTop(first);

        Assert.That(_store.GetAll()[0].Id, Is.EqualTo(first));
        Assert.That(_store.Get(first)!.LastUsedUtc, Is.EqualTo(_time.Now));
    }

    [Test]
    public void Delete_RemovesClipAndItsFormats()
    {
        var id = _store.Add([TestData.UnicodeText("one"), TestData.Rtf("r")]).Id;

        Assert.That(_store.Delete(id), Is.True);
        Assert.That(_store.Get(id), Is.Null);
        Assert.That(_store.GetFormats(id), Is.Empty);
        Assert.That(_store.Delete(id), Is.False);
    }

    [Test]
    public void SetDescription_SetsTrimsAndClears()
    {
        var id = _store.Add([TestData.UnicodeText("one")]).Id;

        _store.SetDescription(id, "  note  ");
        Assert.That(_store.Get(id)!.Description, Is.EqualTo("note"));

        _store.SetDescription(id, "   ");
        Assert.That(_store.Get(id)!.Description, Is.Null);
    }

    [Test]
    public void ApplyRetention_KeepsNewestMaxEntries()
    {
        var ids = Enumerable.Range(0, 5).Select(i => _store.Add([TestData.UnicodeText($"clip {i}")]).Id).ToList();
        _store.MoveToTop(ids[0]);

        var deleted = _store.ApplyRetention(maxEntries: 3, expireAfterDays: null);

        Assert.That(deleted, Is.EqualTo(2));
        Assert.That(_store.GetAll().Select(c => c.Id), Is.EqualTo(new[] { ids[0], ids[4], ids[3] }));
        Assert.That(_store.GetFormats(ids[1]), Is.Empty);
    }

    [Test]
    public void ApplyRetention_ExpiresUnusedClipsOnlyWhenEnabled()
    {
        var old = _store.Add([TestData.UnicodeText("old")]).Id;
        _time.Advance(TimeSpan.FromDays(10));
        var recent = _store.Add([TestData.UnicodeText("recent")]).Id;

        Assert.That(_store.ApplyRetention(1000, expireAfterDays: null), Is.Zero);
        Assert.That(_store.ApplyRetention(1000, expireAfterDays: 7), Is.EqualTo(1));
        Assert.That(_store.GetAll().Select(c => c.Id), Is.EqualTo(new[] { recent }));
        Assert.That(_store.Get(old), Is.Null);
    }

    [Test]
    public void ApplyRetention_UsingAClipResetsItsExpiry()
    {
        var id = _store.Add([TestData.UnicodeText("used")]).Id;
        _time.Advance(TimeSpan.FromDays(10));
        _store.MoveToTop(id);

        Assert.That(_store.ApplyRetention(1000, expireAfterDays: 7), Is.Zero);
    }
}
