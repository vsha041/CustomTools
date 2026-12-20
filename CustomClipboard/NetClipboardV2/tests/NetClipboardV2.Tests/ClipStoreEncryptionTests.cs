using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using NetClipboardV2.Core;

namespace NetClipboardV2.Tests;

public class ClipStoreEncryptionTests
{
    private string _directory = null!;
    private string _path = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), "NetClipboardV2Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "clips.db");
    }

    [TearDown]
    public void TearDown()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    [Test]
    public void SavedFiles_ContainNoReadableClipContents()
    {
        var store = OpenStore();
        var formats = new[] { TestData.UnicodeText("SecretClipText"), TestData.AnsiText("SecretClipText"), TestData.Rtf(@"{\rtf1 SecretClipText}") };
        var id = store.Add(formats, thumbnail: Encoding.UTF8.GetBytes("SecretThumbnail")).Id;
        store.SetDescription(id, "SecretDescription");

        // Look while the store is open (the newest data is in the -wal file) and again after closing it.
        var whileOpen = ReadAllFiles();
        SqliteConnection.ClearAllPools();
        var afterClosing = ReadAllFiles();

        Assert.Multiple(() =>
        {
            foreach (var secret in new[] { "SecretClipText", "SecretDescription", "SecretThumbnail", ClipContent.ComputeHash(formats) })
            {
                foreach (var encoding in new[] { Encoding.UTF8, Encoding.Unicode })
                {
                    Assert.That(whileOpen.AsSpan().IndexOf(encoding.GetBytes(secret)), Is.EqualTo(-1), $"{secret} while open");
                    Assert.That(afterClosing.AsSpan().IndexOf(encoding.GetBytes(secret)), Is.EqualTo(-1), $"{secret} after closing");
                }
            }

            // Proves that the search above looks at the right files: format names are not encrypted.
            Assert.That(whileOpen.AsSpan().IndexOf("CF_UNICODETEXT"u8), Is.Not.EqualTo(-1));
            Assert.That(afterClosing.AsSpan().IndexOf("CF_UNICODETEXT"u8), Is.Not.EqualTo(-1));
        });
    }

    [Test]
    public void ReopenedStore_ReadsClipsAndStillFindsDuplicates()
    {
        var formats = new[] { TestData.UnicodeText("héllo 世界") };
        var id = OpenStore().Add(formats, thumbnail: [1, 2, 3]).Id;
        OpenStore().SetDescription(id, "nöte");
        SqliteConnection.ClearAllPools();

        var reopened = OpenStore();

        var clip = reopened.Get(id)!;
        Assert.Multiple(() =>
        {
            Assert.That(clip.Text, Is.EqualTo("héllo 世界"));
            Assert.That(clip.Description, Is.EqualTo("nöte"));
            Assert.That(clip.Thumbnail, Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(reopened.GetFormats(id)[0].Data, Is.EqualTo(formats[0].Data));
            Assert.That(reopened.Add(formats), Is.EqualTo(new AddResult(id, IsNew: false)));
        });
    }

    [Test]
    public void Initialize_DeletesUnencryptedHistoryOnce()
    {
        Execute("""
            CREATE TABLE Clips(Id INTEGER PRIMARY KEY AUTOINCREMENT, SortOrder INTEGER NOT NULL, Text TEXT NULL);
            INSERT INTO Clips(SortOrder, Text) VALUES(1, 'OldReadableText');
            PRAGMA user_version = 1;
            """);
        SqliteConnection.ClearAllPools();

        var store = new ClipStore(_path);
        Assert.That(store.Initialize(), Is.True);
        Assert.That(store.Count(), Is.Zero);
        Assert.That(ReadAllFiles().AsSpan().IndexOf("OldReadableText"u8), Is.EqualTo(-1));

        store.Add([TestData.UnicodeText("new")]);
        Assert.That(new ClipStore(_path).Initialize(), Is.False);
        Assert.That(store.Count(), Is.EqualTo(1));
    }

    [Test]
    public void Initialize_KeepsEncryptedHistoryWhoseVersionWasSetBack()
    {
        OpenStore().Add([TestData.UnicodeText("keep me")]);
        Execute("PRAGMA user_version = 1");

        var store = new ClipStore(_path);

        Assert.That(store.Initialize(), Is.False);
        Assert.That(store.GetAll()[0].Text, Is.EqualTo("keep me"));
    }

    [Test]
    public void Initialize_RefusesHistoryFromNewerVersion()
    {
        OpenStore().Add([TestData.UnicodeText("keep me")]);
        Execute("PRAGMA user_version = 99");

        Assert.That(() => new ClipStore(_path).Initialize(), Throws.InvalidOperationException);
        Assert.That(File.Exists(_path), Is.True);
    }

    [Test]
    public void LockedKey_ChangesNothingUntilSetAside()
    {
        var id = OpenStore().Add([TestData.UnicodeText("locked")]).Id;
        var locked = new ClipStore(_path, keyProtector: new FailingKeyProtector());

        Assert.That(() => locked.Initialize(), Throws.InstanceOf<KeyUnavailableException>());
        Assert.That(OpenStore().Get(id)!.Text, Is.EqualTo("locked"), "still readable when the key works again");

        var keptPath = locked.SetAsideDatabase();
        var fresh = OpenStore();
        Assert.That(fresh.Count(), Is.Zero);

        var kept = new ClipStore(keptPath);
        kept.Initialize();
        Assert.That(kept.Get(id)!.Text, Is.EqualTo("locked"));
    }

    [Test]
    public void MissingKey_IsNotReplacedWhileClipsExist()
    {
        OpenStore().Add([TestData.UnicodeText("one")]);
        Execute("DELETE FROM ClipKey");

        Assert.That(() => new ClipStore(_path).Initialize(), Throws.InstanceOf<KeyUnavailableException>());
    }

    [Test]
    public void DamagedClip_IsShownAsUnreadableAndCanBeDeleted()
    {
        var store = OpenStore();
        var damaged = store.Add([TestData.UnicodeText("one")]).Id;
        var good = store.Add([TestData.UnicodeText("two")]).Id;

        // Values copied from another clip must be rejected too, not only random damage.
        Execute($"""
            UPDATE Clips SET Text = (SELECT Text FROM Clips WHERE Id = {good}) WHERE Id = {damaged};
            UPDATE ClipFormats SET Data = (SELECT Data FROM ClipFormats WHERE ClipId = {good}) WHERE ClipId = {damaged};
            """);

        var clips = store.GetAll().ToDictionary(c => c.Id);
        Assert.Multiple(() =>
        {
            Assert.That(clips[good].Text, Is.EqualTo("two"));
            Assert.That(clips[damaged].Text, Is.Null);
            Assert.That(clips[damaged].Title, Is.EqualTo(ClipStore.UnreadableClipDescription));
            Assert.That(() => store.GetFormats(damaged), Throws.InstanceOf<CryptographicException>());
            Assert.That(store.Delete(damaged), Is.True);
        });
    }

    private ClipStore OpenStore()
    {
        var store = new ClipStore(_path);
        store.Initialize();
        return store;
    }

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={_path}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    /// <summary>The bytes of every file in the data folder, read while SQLite may still have them open.</summary>
    private byte[] ReadAllFiles()
    {
        using var all = new MemoryStream();
        foreach (var file in Directory.GetFiles(_directory))
        {
            // SQLite locks part of the -shm file. It is only an index of the -wal file and holds no values.
            if (file.EndsWith("-shm", StringComparison.Ordinal))
            {
                continue;
            }

            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            stream.CopyTo(all);
        }

        return all.ToArray();
    }

    private sealed class FailingKeyProtector : IKeyProtector
    {
        public byte[] Protect(byte[] key) => throw new CryptographicException("locked");

        public byte[] Unprotect(byte[] protectedKey) => throw new CryptographicException("locked");
    }
}
