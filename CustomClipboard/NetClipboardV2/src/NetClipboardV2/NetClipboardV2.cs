// NetClipboardV2: a basic Ditto-style clipboard manager for Windows (C# / WPF / .NET 10).
//
// All of the app's C# is in this one file. The window layouts are in App.xaml, PopupWindow.xaml,
// SettingsWindow.xaml and DescriptionWindow.xaml. Same behaviour as NetClipboardV2 (V1), which
// keeps this code in separate files and projects.
//
// Sections, in order: CORE; INTEROP; SERVICES; VIEWS; APP.

[assembly: System.Windows.ThemeInfo(
    System.Windows.ResourceDictionaryLocation.None,
    System.Windows.ResourceDictionaryLocation.SourceAssembly)]

// ================================================================================================
// CORE: clipboard formats, content parsing, storage, search, settings (no UI)
// ================================================================================================

// ---- ClipFormatNames.cs --------------------------------------------------------------------------
namespace NetClipboardV2.Core
{
    /// <summary>
    /// Names used to store clipboard formats. Standard Win32 formats use their CF_ constant name;
    /// registered formats use the name they are registered under.
    /// </summary>
    public static class ClipFormatNames
    {
        public const string UnicodeText = "CF_UNICODETEXT";
        public const string Text = "CF_TEXT";
        public const string Rtf = "Rich Text Format";
        public const string Html = "HTML Format";
        public const string FileDrop = "CF_HDROP";
        public const string Dib = "CF_DIB";
        public const string Png = "PNG";

        /// <summary>The 7 formats Ditto saves by default.</summary>
        public static IReadOnlyList<string> Defaults { get; } =
            [UnicodeText, Text, Rtf, Html, FileDrop, Dib, Png];
    }
}

// ---- ClipModels.cs -------------------------------------------------------------------------------
namespace NetClipboardV2.Core
{
    /// <summary>The raw bytes of one clipboard format, exactly as Windows returned them.</summary>
    public sealed record ClipFormatData(string Format, byte[] Data);

    /// <summary>What a clip mainly contains; decides its preview and whether plain-text paste is possible.</summary>
    public enum ClipKind
    {
        Text = 0,
        Files = 1,
        Image = 2,
        Other = 3,
    }

    /// <summary>Result of adding a clip: the clip's id, and whether it was new or an existing duplicate moved to the top.</summary>
    public readonly record struct AddResult(long Id, bool IsNew);

    /// <summary>A clip as shown in the history list (without its format data).</summary>
    public sealed class ClipSummary
    {
        public long Id { get; init; }
        public ClipKind Kind { get; init; }

        /// <summary>The clip's plain text: its text, or its file paths one per line. Null for images.</summary>
        public string? Text { get; init; }

        /// <summary>A description the user typed. When set, it is shown instead of the text.</summary>
        public string? Description { get; init; }

        public int? ImageWidth { get; init; }
        public int? ImageHeight { get; init; }

        /// <summary>A small PNG preview for image clips, made by the app when the clip was captured.</summary>
        public byte[]? Thumbnail { get; init; }

        public DateTimeOffset CreatedUtc { get; init; }
        public DateTimeOffset LastUsedUtc { get; init; }

        /// <summary>True when the clip can be pasted as unformatted text (it has text or file paths).</summary>
        public bool CanPastePlainText => !string.IsNullOrEmpty(Text);

        /// <summary>True when the clip has formats besides plain text: RTF, HTML, copied files or an image.</summary>
        public bool HasOtherFormats { get; init; }

        /// <summary>
        /// True when "Actual Text" pastes something different from the default plain-text paste: the clip has
        /// text and also formatting, files or an image. (Clips without text already paste their original by default.)
        /// </summary>
        public bool OfferActualText => CanPastePlainText && HasOtherFormats;

        /// <summary>The one-line title shown in the list.</summary>
        public string Title => ClipContent.MakeTitle(this);
    }
}

// ---- ClipContent.cs ------------------------------------------------------------------------------
namespace NetClipboardV2.Core
{
    using System.Buffers.Binary;
    using System.Globalization;
    using System.IO;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>Reads meaning out of raw clipboard format bytes: text, file paths, image size, kind and hash.</summary>
    public static class ClipContent
    {
        private static readonly Encoding AnsiEncoding = CreateAnsiEncoding();

        public static ClipFormatData? Find(IReadOnlyList<ClipFormatData> formats, string format) =>
            formats.FirstOrDefault(f => string.Equals(f.Format, format, StringComparison.Ordinal));

        /// <summary>Text from CF_UNICODETEXT, or CF_TEXT if that is all there is. Null when the clip has no text.</summary>
        public static string? GetText(IReadOnlyList<ClipFormatData> formats)
        {
            var unicode = Find(formats, ClipFormatNames.UnicodeText);
            if (unicode is not null)
            {
                return DecodeUtf16(unicode.Data);
            }

            var ansi = Find(formats, ClipFormatNames.Text);
            return ansi is null ? null : DecodeAnsi(ansi.Data);
        }

        /// <summary>File paths stored in a CF_HDROP (DROPFILES) block.</summary>
        public static IReadOnlyList<string> GetFilePaths(byte[] dropFiles)
        {
            // DROPFILES: DWORD pFiles; POINT pt; BOOL fNC; BOOL fWide; then the list of
            // null-terminated paths, ending with an extra null.
            const int headerSize = 20;
            if (dropFiles.Length < headerSize)
            {
                return [];
            }

            var offset = (int)BinaryPrimitives.ReadUInt32LittleEndian(dropFiles);
            var wide = BinaryPrimitives.ReadInt32LittleEndian(dropFiles.AsSpan(16)) != 0;
            if (offset < headerSize || offset >= dropFiles.Length)
            {
                return [];
            }

            var list = dropFiles.AsSpan(offset);
            var text = wide ? Encoding.Unicode.GetString(list[..(list.Length & ~1)]) : AnsiEncoding.GetString(list);
            var end = text.IndexOf("\0\0", StringComparison.Ordinal);
            if (end >= 0)
            {
                text = text[..end];
            }

            return text.Split('\0', StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>File paths of the clip, or an empty list when it has no CF_HDROP.</summary>
        public static IReadOnlyList<string> GetFilePaths(IReadOnlyList<ClipFormatData> formats)
        {
            var drop = Find(formats, ClipFormatNames.FileDrop);
            return drop is null ? [] : GetFilePaths(drop.Data);
        }

        /// <summary>Pixel size from the PNG, else the DIB. Null when the clip has no readable image.</summary>
        public static (int Width, int Height)? GetImageSize(IReadOnlyList<ClipFormatData> formats)
        {
            var png = Find(formats, ClipFormatNames.Png);
            if (png is not null && TryGetPngSize(png.Data, out var size))
            {
                return size;
            }

            var dib = Find(formats, ClipFormatNames.Dib);
            if (dib is not null && DibConverter.TryGetSize(dib.Data, out size))
            {
                return size;
            }

            return null;
        }

        public static ClipKind GetKind(IReadOnlyList<ClipFormatData> formats)
        {
            if (GetFilePaths(formats).Count > 0)
            {
                return ClipKind.Files;
            }

            if (!string.IsNullOrWhiteSpace(GetText(formats)))
            {
                return ClipKind.Text;
            }

            if (GetImageSize(formats) is not null)
            {
                return ClipKind.Image;
            }

            return ClipKind.Other;
        }

        /// <summary>
        /// The text pasted by "paste as plain text": the clip's text, or its file paths one per line.
        /// Null for clips without text (images).
        /// </summary>
        public static string? GetPlainText(IReadOnlyList<ClipFormatData> formats)
        {
            var paths = GetFilePaths(formats);
            if (paths.Count > 0)
            {
                return string.Join("\r\n", paths);
            }

            var text = GetText(formats);
            return string.IsNullOrEmpty(text) ? null : text;
        }

        /// <summary>A hash of all formats, used to spot a clip that is already in the history.</summary>
        public static string ComputeHash(IReadOnlyList<ClipFormatData> formats)
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            Span<byte> length = stackalloc byte[8];
            foreach (var format in formats.OrderBy(f => f.Format, StringComparer.Ordinal))
            {
                hash.AppendData(Encoding.UTF8.GetBytes(format.Format));
                BinaryPrimitives.WriteInt64LittleEndian(length, format.Data.LongLength);
                hash.AppendData(length);
                hash.AppendData(format.Data);
            }

            return Convert.ToHexString(hash.GetHashAndReset());
        }

        /// <summary>Collapses whitespace to single spaces and cuts the text to <paramref name="maxLength"/> characters.</summary>
        public static string MakePreview(string text, int maxLength)
        {
            var builder = new StringBuilder(Math.Min(text.Length, maxLength + 1));
            var pendingSpace = false;
            foreach (var c in text)
            {
                if (char.IsWhiteSpace(c) || char.IsControl(c))
                {
                    pendingSpace = builder.Length > 0;
                    continue;
                }

                if (pendingSpace)
                {
                    builder.Append(' ');
                    pendingSpace = false;
                }

                builder.Append(c);
                if (builder.Length > maxLength)
                {
                    return builder.ToString(0, maxLength) + "…";
                }
            }

            return builder.ToString();
        }

        public static string MakeTitle(ClipSummary clip)
        {
            if (!string.IsNullOrWhiteSpace(clip.Description))
            {
                return MakePreview(clip.Description, 300);
            }

            switch (clip.Kind)
            {
                case ClipKind.Files:
                    var paths = (clip.Text ?? string.Empty).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
                    var names = paths.Select(p => Path.GetFileName(p.TrimEnd('\\')) is { Length: > 0 } n ? n : p);
                    return paths.Length == 1
                        ? names.First()
                        : $"{paths.Length} files: " + MakePreview(string.Join(", ", names), 280);
                case ClipKind.Text:
                    return MakePreview(clip.Text ?? string.Empty, 300);
                case ClipKind.Image:
                    return clip.ImageWidth is int w && clip.ImageHeight is int h ? $"Image {w} × {h}" : "Image";
                default:
                    return "(formatted content without text)";
            }
        }

        private static string DecodeUtf16(byte[] data)
        {
            var text = Encoding.Unicode.GetString(data, 0, data.Length & ~1);
            var end = text.IndexOf('\0');
            return end >= 0 ? text[..end] : text;
        }

        private static string DecodeAnsi(byte[] data)
        {
            var end = Array.IndexOf(data, (byte)0);
            return AnsiEncoding.GetString(data, 0, end >= 0 ? end : data.Length);
        }

        private static Encoding CreateAnsiEncoding()
        {
            try
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
            {
                return Encoding.Latin1;
            }
        }

        private static bool TryGetPngSize(byte[] png, out (int Width, int Height) size)
        {
            // 8-byte signature, then the IHDR chunk: length(4) "IHDR"(4) width(4) height(4), big-endian.
            ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            if (png.Length < 24 || !png.AsSpan(0, 8).SequenceEqual(signature))
            {
                size = default;
                return false;
            }

            size = ((int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(16)), (int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(20)));
            return size.Width > 0 && size.Height > 0;
        }
    }
}

// ---- DibConverter.cs -----------------------------------------------------------------------------
namespace NetClipboardV2.Core
{
    using System.Buffers.Binary;

    /// <summary>Helpers for CF_DIB data (a BITMAPINFOHEADER followed by pixels, without a file header).</summary>
    public static class DibConverter
    {
        private const int FileHeaderSize = 14;
        private const uint BiBitFields = 3;

        public static bool TryGetSize(byte[] dib, out (int Width, int Height) size)
        {
            size = default;
            if (dib.Length < 40)
            {
                return false;
            }

            var width = BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(4));
            var height = BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(8));
            if (width <= 0 || height == 0 || height == int.MinValue)
            {
                return false;
            }

            size = (width, Math.Abs(height));
            return true;
        }

        /// <summary>
        /// Adds a BITMAPFILEHEADER so the DIB can be read by normal .bmp decoders.
        /// Returns null if the data doesn't look like a DIB.
        /// </summary>
        public static byte[]? ToBmpFile(byte[] dib)
        {
            if (dib.Length < 40)
            {
                return null;
            }

            var headerSize = BinaryPrimitives.ReadUInt32LittleEndian(dib);
            if (headerSize < 40 || headerSize > dib.Length)
            {
                return null;
            }

            var bitCount = BinaryPrimitives.ReadUInt16LittleEndian(dib.AsSpan(14));
            var compression = BinaryPrimitives.ReadUInt32LittleEndian(dib.AsSpan(16));
            var colorsUsed = BinaryPrimitives.ReadUInt32LittleEndian(dib.AsSpan(32));

            long colorTableSize = colorsUsed > 0 ? colorsUsed * 4L : bitCount <= 8 ? (1L << bitCount) * 4 : 0;
            long masksSize = compression == BiBitFields && headerSize == 40 ? 12 : 0;
            var pixelOffset = FileHeaderSize + headerSize + masksSize + colorTableSize;
            if (pixelOffset > FileHeaderSize + (long)dib.Length)
            {
                return null;
            }

            var bmp = new byte[FileHeaderSize + dib.Length];
            bmp[0] = (byte)'B';
            bmp[1] = (byte)'M';
            BinaryPrimitives.WriteUInt32LittleEndian(bmp.AsSpan(2), (uint)bmp.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(bmp.AsSpan(10), (uint)pixelOffset);
            dib.CopyTo(bmp, FileHeaderSize);
            return bmp;
        }
    }
}

// ---- ClipCipher.cs -------------------------------------------------------------------------------
namespace NetClipboardV2.Core
{
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>Encrypts the history's key so that it can be saved next to the history.</summary>
    public interface IKeyProtector
    {
        byte[] Protect(byte[] key);

        /// <summary>Throws <see cref="CryptographicException"/> when the key can't be unlocked.</summary>
        byte[] Unprotect(byte[] protectedKey);
    }

    /// <summary>Protects the key with Windows DPAPI: only the same Windows account can unlock it. Needs no admin rights.</summary>
    public sealed class DpapiKeyProtector : IKeyProtector
    {
        public byte[] Protect(byte[] key) =>
            ProtectedData.Protect(key, optionalEntropy: null, DataProtectionScope.CurrentUser);

        public byte[] Unprotect(byte[] protectedKey) =>
            ProtectedData.Unprotect(protectedKey, optionalEntropy: null, DataProtectionScope.CurrentUser);
    }

    /// <summary>The saved history exists, but its key can't be unlocked, so the history can't be read.</summary>
    public sealed class KeyUnavailableException(string message, Exception? innerException = null)
        : Exception(message, innerException);

    /// <summary>
    /// Encrypts values with AES-256-GCM. Each encrypted value is: nonce (12 bytes), tag (16 bytes), encrypted data.
    /// The nonce is new and random every time; it isn't secret, but must never repeat with the same key.
    /// </summary>
    public sealed class ClipCipher
    {
        public const int KeySize = 32;
        private const int NonceSize = 12;
        private const int TagSize = 16;

        private readonly byte[] _encryptionKey;
        private readonly byte[] _hashKey;

        public ClipCipher(byte[] key)
        {
            if (key.Length != KeySize)
            {
                throw new ArgumentException($"The key must be {KeySize} bytes.", nameof(key));
            }

            // Separate keys for the two jobs, both derived from the one saved key.
            _encryptionKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, key, KeySize, info: "NetClipboardV2 clip encryption"u8.ToArray());
            _hashKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, key, KeySize, info: "NetClipboardV2 duplicate check"u8.ToArray());
        }

        public static byte[] CreateKey() => RandomNumberGenerator.GetBytes(KeySize);

        /// <param name="data">What to encrypt.</param>
        /// <param name="context">Where the value belongs, e.g. "Text:12". Decrypting needs the same context, so a
        /// value moved to another clip or column is rejected.</param>
        public byte[] Encrypt(byte[] data, string context)
        {
            var result = new byte[NonceSize + TagSize + data.Length];
            var nonce = result.AsSpan(0, NonceSize);
            RandomNumberGenerator.Fill(nonce);
            using var aes = new AesGcm(_encryptionKey, TagSize);
            aes.Encrypt(nonce, data, result.AsSpan(NonceSize + TagSize), result.AsSpan(NonceSize, TagSize), Encoding.UTF8.GetBytes(context));
            return result;
        }

        /// <summary>Throws <see cref="CryptographicException"/> if the value was changed, damaged or encrypted with another key.</summary>
        public byte[] Decrypt(byte[] encrypted, string context)
        {
            if (encrypted.Length < NonceSize + TagSize)
            {
                throw new CryptographicException("The encrypted value is too short.");
            }

            var data = new byte[encrypted.Length - NonceSize - TagSize];
            using var aes = new AesGcm(_encryptionKey, TagSize);
            aes.Decrypt(encrypted.AsSpan(0, NonceSize), encrypted.AsSpan(NonceSize + TagSize), encrypted.AsSpan(NonceSize, TagSize),
                data, Encoding.UTF8.GetBytes(context));
            return data;
        }

        /// <summary>
        /// Turns a clip's hash into one that only this key can produce. A plain hash would let anyone who
        /// can read the database check whether a guessed text is in the history.
        /// </summary>
        public string KeyedHash(string hash) =>
            Convert.ToHexString(HMACSHA256.HashData(_hashKey, Encoding.UTF8.GetBytes(hash)));
    }
}

// ---- ClipStore.cs --------------------------------------------------------------------------------
namespace NetClipboardV2.Core
{
    using System.IO;
    using System.Security.Cryptography;
    using System.Text;
    using Microsoft.Data.Sqlite;

    /// <summary>
    /// Saves clips in a SQLite database: one row per clip in Clips, and its raw format bytes in ClipFormats.
    /// History order is the SortOrder column (highest first); a clip moves to the top by getting a new, higher value.
    /// Everything that shows what was copied (text, description, thumbnail, format data) is encrypted before it
    /// reaches SQLite. The key is in the ClipKey table, itself encrypted by <see cref="IKeyProtector"/>.
    /// Dates, kind, image size and format names are not encrypted.
    /// </summary>
    public sealed class ClipStore
    {
        private const int UnencryptedSchemaVersion = 1;
        private const int SchemaVersion = 2;

        /// <summary>Shown instead of the text of a clip that can't be decrypted, so that it can still be deleted.</summary>
        public const string UnreadableClipDescription = "(This clip is damaged and can't be read)";

        private readonly string _databasePath;
        private readonly string _connectionString;
        private readonly TimeProvider _time;
        private readonly IKeyProtector _keyProtector;
        private ClipCipher? _cipher;

        public ClipStore(string databasePath, TimeProvider? time = null, IKeyProtector? keyProtector = null)
        {
            _databasePath = databasePath;
            _keyProtector = keyProtector ?? new DpapiKeyProtector();
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                ForeignKeys = true,
                Pooling = true,
            }.ToString();
            _time = time ?? TimeProvider.System;
        }

        private ClipCipher Cipher => _cipher ?? throw new InvalidOperationException("Call Initialize first.");

        /// <summary>
        /// Creates the database, tables and key if they don't exist yet, and unlocks the key. A history saved by a
        /// version without encryption is deleted first. Returns true if that happened.
        /// </summary>
        /// <exception cref="KeyUnavailableException">The history's key can't be unlocked. Nothing was changed.</exception>
        public bool Initialize()
        {
            var deletedUnencrypted = DeleteUnencryptedDatabase();

            using var connection = Open();
            Execute(connection, "PRAGMA auto_vacuum = FULL;"); // only takes effect on a new, empty database
            Execute(connection, "PRAGMA journal_mode = WAL;");
            using var transaction = connection.BeginTransaction();
            Execute(connection, """
                CREATE TABLE IF NOT EXISTS ClipKey(
                    Id INTEGER PRIMARY KEY CHECK (Id = 1),
                    ProtectedKey BLOB NOT NULL);
                CREATE TABLE IF NOT EXISTS Clips(
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    SortOrder INTEGER NOT NULL,
                    CreatedUtc INTEGER NOT NULL,
                    LastUsedUtc INTEGER NOT NULL,
                    Kind INTEGER NOT NULL,
                    Text BLOB NULL,
                    Description BLOB NULL,
                    ImageWidth INTEGER NULL,
                    ImageHeight INTEGER NULL,
                    Hash TEXT NOT NULL,
                    Thumbnail BLOB NULL);
                CREATE INDEX IF NOT EXISTS IX_Clips_SortOrder ON Clips(SortOrder DESC);
                CREATE INDEX IF NOT EXISTS IX_Clips_Hash ON Clips(Hash);
                CREATE TABLE IF NOT EXISTS ClipFormats(
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ClipId INTEGER NOT NULL REFERENCES Clips(Id) ON DELETE CASCADE,
                    Format TEXT NOT NULL,
                    Data BLOB NOT NULL);
                CREATE INDEX IF NOT EXISTS IX_ClipFormats_ClipId ON ClipFormats(ClipId);
                """);
            _cipher = new ClipCipher(LoadOrCreateKey(connection));
            Execute(connection, $"PRAGMA user_version = {SchemaVersion};");
            transaction.Commit();
            return deletedUnencrypted;
        }

        /// <summary>
        /// Renames the database so that <see cref="Initialize"/> can start a new one. For a history whose key
        /// can't be unlocked. Returns the new path.
        /// </summary>
        public string SetAsideDatabase()
        {
            CloseConnections();
            var newPath = Path.Combine(Path.GetDirectoryName(_databasePath)!,
                $"{Path.GetFileNameWithoutExtension(_databasePath)}.locked-{_time.GetLocalNow():yyyyMMdd-HHmmss}.db");

            // SQLite normally removes its -wal file itself; if one is left, it belongs with the old database.
            if (File.Exists(_databasePath + "-wal"))
            {
                File.Move(_databasePath + "-wal", newPath + "-wal");
            }

            File.Delete(_databasePath + "-shm");
            File.Move(_databasePath, newPath);
            return newPath;
        }

        private bool DeleteUnencryptedDatabase()
        {
            if (!File.Exists(_databasePath))
            {
                return false;
            }

            using (var connection = Open())
            {
                var version = Convert.ToInt32(Scalar(connection, "PRAGMA user_version"));
                if (version > SchemaVersion)
                {
                    throw new InvalidOperationException("The clipboard history was saved by a newer version of this app.");
                }

                // Also check for a key: an old build that opens a new database sets its version back to 1.
                var hasKey = Scalar(connection, "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'ClipKey'") is not null;
                if (version != UnencryptedSchemaVersion || hasKey)
                {
                    return false;
                }
            }

            CloseConnections();
            File.Delete(_databasePath + "-wal");
            File.Delete(_databasePath + "-shm");
            File.Delete(_databasePath);
            return true;
        }

        private byte[] LoadOrCreateKey(SqliteConnection connection)
        {
            if (Scalar(connection, "SELECT ProtectedKey FROM ClipKey WHERE Id = 1") is byte[] protectedKey)
            {
                byte[] savedKey;
                try
                {
                    savedKey = _keyProtector.Unprotect(protectedKey);
                }
                catch (CryptographicException ex)
                {
                    throw new KeyUnavailableException("Windows couldn't unlock the clipboard history's key.", ex);
                }

                return savedKey.Length == ClipCipher.KeySize
                    ? savedKey
                    : throw new KeyUnavailableException("The clipboard history's key is damaged.");
            }

            // Never make a new key for clips that were encrypted with a lost one.
            if (Scalar(connection, "SELECT 1 FROM Clips LIMIT 1") is not null)
            {
                throw new KeyUnavailableException("The clipboard history's key is missing.");
            }

            var key = ClipCipher.CreateKey();
            Execute(connection, "INSERT INTO ClipKey(Id, ProtectedKey) VALUES(1, $key)", ("$key", _keyProtector.Protect(key)));
            return key;
        }

        /// <summary>
        /// Adds a clip at the top of the history. If an identical clip is already saved, that clip
        /// is moved to the top instead and no duplicate is created.
        /// </summary>
        public AddResult Add(IReadOnlyList<ClipFormatData> formats, byte[]? thumbnail = null)
        {
            if (formats.Count == 0)
            {
                throw new ArgumentException("A clip needs at least one format.", nameof(formats));
            }

            var hash = Cipher.KeyedHash(ClipContent.ComputeHash(formats));
            var now = _time.GetUtcNow().ToUnixTimeMilliseconds();

            using var connection = Open();
            using var transaction = connection.BeginTransaction();

            var existing = Scalar(connection, "SELECT Id FROM Clips WHERE Hash = $hash LIMIT 1", ("$hash", hash));
            if (existing is long existingId)
            {
                Execute(connection, """
                    UPDATE Clips SET SortOrder = (SELECT COALESCE(MAX(SortOrder), 0) + 1 FROM Clips), LastUsedUtc = $now
                    WHERE Id = $id
                    """, ("$now", now), ("$id", existingId));
                transaction.Commit();
                return new AddResult(existingId, IsNew: false);
            }

            var size = ClipContent.GetImageSize(formats);
            var kind = ClipContent.GetKind(formats);
            Execute(connection, """
                INSERT INTO Clips(SortOrder, CreatedUtc, LastUsedUtc, Kind, Text, Description, ImageWidth, ImageHeight, Hash, Thumbnail)
                VALUES((SELECT COALESCE(MAX(SortOrder), 0) + 1 FROM Clips), $now, $now, $kind, NULL, NULL, $width, $height, $hash, NULL)
                """,
                ("$now", now),
                ("$kind", (int)kind),
                ("$width", size?.Width),
                ("$height", size?.Height),
                ("$hash", hash));
            var id = (long)Scalar(connection, "SELECT last_insert_rowid()")!;

            // Encrypted values are tied to the clip's Id, which is only known now.
            Execute(connection, "UPDATE Clips SET Text = $text, Thumbnail = $thumbnail WHERE Id = $id",
                ("$text", EncryptText(ClipContent.GetPlainText(formats), TextContext(id))),
                ("$thumbnail", thumbnail is null ? null : Cipher.Encrypt(thumbnail, ThumbnailContext(id))),
                ("$id", id));

            foreach (var format in formats)
            {
                Execute(connection, "INSERT INTO ClipFormats(ClipId, Format, Data) VALUES($id, $format, $data)",
                    ("$id", id), ("$format", format.Format), ("$data", Cipher.Encrypt(format.Data, FormatContext(id, format.Format))));
            }

            transaction.Commit();
            return new AddResult(id, IsNew: true);
        }

        /// <summary>All clips, newest (top of the history) first.</summary>
        public IReadOnlyList<ClipSummary> GetAll()
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = $"{SelectSummary} ORDER BY SortOrder DESC";
            return ReadSummaries(command);
        }

        public ClipSummary? Get(long id)
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = $"{SelectSummary} WHERE Id = $id";
            command.Parameters.AddWithValue("$id", id);
            return ReadSummaries(command).FirstOrDefault();
        }

        /// <summary>The clip's saved formats, in the order they were on the clipboard.</summary>
        /// <exception cref="CryptographicException">The saved data is damaged and can't be decrypted.</exception>
        public IReadOnlyList<ClipFormatData> GetFormats(long id)
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT Format, Data FROM ClipFormats WHERE ClipId = $id ORDER BY Id";
            command.Parameters.AddWithValue("$id", id);
            using var reader = command.ExecuteReader();
            var formats = new List<ClipFormatData>();
            while (reader.Read())
            {
                var format = reader.GetString(0);
                formats.Add(new ClipFormatData(format, Cipher.Decrypt(reader.GetFieldValue<byte[]>(1), FormatContext(id, format))));
            }

            return formats;
        }

        /// <summary>Moves a clip to the top of the history and marks it as just used.</summary>
        public void MoveToTop(long id)
        {
            using var connection = Open();
            Execute(connection, """
                UPDATE Clips SET SortOrder = (SELECT COALESCE(MAX(SortOrder), 0) + 1 FROM Clips), LastUsedUtc = $now
                WHERE Id = $id
                """, ("$now", _time.GetUtcNow().ToUnixTimeMilliseconds()), ("$id", id));
        }

        public bool Delete(long id)
        {
            using var connection = Open();
            return Execute(connection, "DELETE FROM Clips WHERE Id = $id", ("$id", id)) > 0;
        }

        /// <summary>Sets the description shown instead of the clip's text. Null or blank clears it.</summary>
        public void SetDescription(long id, string? description)
        {
            using var connection = Open();
            Execute(connection, "UPDATE Clips SET Description = $description WHERE Id = $id",
                ("$description", EncryptText(string.IsNullOrWhiteSpace(description) ? null : description.Trim(), DescriptionContext(id))),
                ("$id", id));
        }

        /// <summary>
        /// Deletes clips beyond the newest <paramref name="maxEntries"/>, and, when <paramref name="expireAfterDays"/>
        /// is set, clips not used for that many days. Returns how many clips were deleted.
        /// </summary>
        public int ApplyRetention(int maxEntries, int? expireAfterDays)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxEntries);

            using var connection = Open();
            using var transaction = connection.BeginTransaction();
            var deleted = Execute(connection,
                "DELETE FROM Clips WHERE Id NOT IN (SELECT Id FROM Clips ORDER BY SortOrder DESC LIMIT $max)",
                ("$max", maxEntries));

            if (expireAfterDays is int days)
            {
                var cutoff = _time.GetUtcNow().AddDays(-days).ToUnixTimeMilliseconds();
                deleted += Execute(connection, "DELETE FROM Clips WHERE LastUsedUtc < $cutoff", ("$cutoff", cutoff));
            }

            transaction.Commit();
            return deleted;
        }

        public int Count()
        {
            using var connection = Open();
            return Convert.ToInt32(Scalar(connection, "SELECT COUNT(*) FROM Clips"));
        }

        // The last column says whether the clip has any format besides plain text (names only, no data is read).
        private const string SelectSummary =
            "SELECT Id, Kind, Text, Description, ImageWidth, ImageHeight, Thumbnail, CreatedUtc, LastUsedUtc, "
            + "EXISTS(SELECT 1 FROM ClipFormats f WHERE f.ClipId = Clips.Id AND f.Format NOT IN ('"
            + ClipFormatNames.UnicodeText + "', '" + ClipFormatNames.Text + "')) FROM Clips";

        private List<ClipSummary> ReadSummaries(SqliteCommand command)
        {
            using var reader = command.ExecuteReader();
            var clips = new List<ClipSummary>();
            while (reader.Read())
            {
                var id = reader.GetInt64(0);
                string? text = null;
                string? description;
                byte[]? thumbnail = null;
                try
                {
                    text = DecryptText(reader, 2, TextContext(id));
                    description = DecryptText(reader, 3, DescriptionContext(id));
                    thumbnail = Decrypt(reader, 6, ThumbnailContext(id));
                }
                catch (CryptographicException)
                {
                    // One damaged clip must not hide the rest of the history.
                    text = null;
                    description = UnreadableClipDescription;
                }

                clips.Add(new ClipSummary
                {
                    Id = id,
                    Kind = (ClipKind)reader.GetInt32(1),
                    Text = text,
                    Description = description,
                    ImageWidth = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    ImageHeight = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                    Thumbnail = thumbnail,
                    CreatedUtc = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(7)),
                    LastUsedUtc = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(8)),
                    HasOtherFormats = reader.GetInt64(9) != 0,
                });
            }

            return clips;
        }

        private static string TextContext(long clipId) => $"Text:{clipId}";

        private static string DescriptionContext(long clipId) => $"Description:{clipId}";

        private static string ThumbnailContext(long clipId) => $"Thumbnail:{clipId}";

        private static string FormatContext(long clipId, string format) => $"Format:{clipId}:{format}";

        private byte[]? EncryptText(string? text, string context) =>
            text is null ? null : Cipher.Encrypt(Encoding.UTF8.GetBytes(text), context);

        private byte[]? Decrypt(SqliteDataReader reader, int column, string context) =>
            reader.IsDBNull(column) ? null : Cipher.Decrypt(reader.GetFieldValue<byte[]>(column), context);

        private string? DecryptText(SqliteDataReader reader, int column, string context) =>
            Decrypt(reader, column, context) is { } data ? Encoding.UTF8.GetString(data) : null;

        /// <summary>Closes the pooled connections, so that the database file can be renamed or deleted.</summary>
        private void CloseConnections()
        {
            using var connection = new SqliteConnection(_connectionString);
            SqliteConnection.ClearPool(connection);
        }

        private SqliteConnection Open()
        {
            var connection = new SqliteConnection(_connectionString);
            connection.Open();
            return connection;
        }

        private static int Execute(SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters)
        {
            using var command = Create(connection, sql, parameters);
            return command.ExecuteNonQuery();
        }

        private static object? Scalar(SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters)
        {
            using var command = Create(connection, sql, parameters);
            return command.ExecuteScalar();
        }

        private static SqliteCommand Create(SqliteConnection connection, string sql, (string Name, object? Value)[] parameters)
        {
            var command = connection.CreateCommand();
            command.CommandText = sql;
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value ?? DBNull.Value);
            }

            return command;
        }
    }
}

// ---- ClipSearch.cs -------------------------------------------------------------------------------
namespace NetClipboardV2.Core
{
    using System.Text.RegularExpressions;

    public enum SearchMode
    {
        /// <summary>Every word typed must appear somewhere in the clip, ignoring case.</summary>
        Simple = 0,

        /// <summary>The search box is a .NET regular expression, ignoring case.</summary>
        Regex = 1,
    }

    /// <summary>Filters the history list by the text typed in the search box.</summary>
    public static class ClipSearch
    {
        private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);

        /// <summary>
        /// Builds a test for the query. Returns false with an error message when a regex doesn't parse.
        /// A blank query matches everything.
        /// </summary>
        public static bool TryCreateMatcher(string? query, SearchMode mode, out Func<ClipSummary, bool> matcher, out string? error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(query))
            {
                matcher = _ => true;
                return true;
            }

            if (mode == SearchMode.Simple)
            {
                var words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                matcher = clip => words.All(word => Contains(clip.Text, word) || Contains(clip.Description, word));
                return true;
            }

            Regex regex;
            try
            {
                regex = new Regex(query, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
            }
            catch (ArgumentException ex)
            {
                matcher = _ => false;
                error = ex.Message;
                return false;
            }

            matcher = clip => IsMatch(regex, clip.Text) || IsMatch(regex, clip.Description);
            return true;
        }

        private static bool Contains(string? text, string word) =>
            text is not null && text.Contains(word, StringComparison.CurrentCultureIgnoreCase);

        private static bool IsMatch(Regex regex, string? text)
        {
            if (text is null)
            {
                return false;
            }

            try
            {
                return regex.IsMatch(text);
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        }
    }
}

// ---- AppSettings.cs ------------------------------------------------------------------------------
namespace NetClipboardV2.Core
{
    using System.IO;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>Modifier keys for the global hotkey. Values match the Win32 MOD_ flags used by RegisterHotKey.</summary>
    [Flags]
    public enum HotkeyModifiers
    {
        None = 0,
        Alt = 1,
        Control = 2,
        Shift = 4,
        Windows = 8,
    }

    /// <summary>A global hotkey: modifier keys plus a Win32 virtual-key code.</summary>
    public sealed record HotkeyBinding(HotkeyModifiers Modifiers, int VirtualKey)
    {
        /// <summary>VK_OEM_3: the ` / ~ key on a US keyboard.</summary>
        public const int VirtualKeyBacktick = 0xC0;

        /// <summary>Ctrl+`, Ditto's default.</summary>
        public static HotkeyBinding Default { get; } = new(HotkeyModifiers.Control, VirtualKeyBacktick);
    }

    /// <summary>User settings, saved as JSON. "Run at startup" is not stored here: the Windows registry is its source of truth.</summary>
    public sealed class AppSettings
    {
        public const int DefaultMaxEntries = 1000;
        public const int MinMaxEntries = 10;
        public const int MaxMaxEntries = 100_000;
        public const int MinExpireDays = 1;
        public const int MaxExpireDays = 3650;

        public HotkeyBinding Hotkey { get; set; } = HotkeyBinding.Default;
        public int MaxEntries { get; set; } = DefaultMaxEntries;
        public bool ExpireEnabled { get; set; }
        public int ExpireAfterDays { get; set; } = 30;
        public SearchMode SearchMode { get; set; } = SearchMode.Simple;

        /// <summary>Days after which unused clips are deleted, or null when expiry is off.</summary>
        [JsonIgnore]
        public int? EffectiveExpireDays => ExpireEnabled ? ExpireAfterDays : null;

        /// <summary>Clamps values into their allowed ranges (for hand-edited or old settings files).</summary>
        public AppSettings Normalize()
        {
            MaxEntries = Math.Clamp(MaxEntries, MinMaxEntries, MaxMaxEntries);
            ExpireAfterDays = Math.Clamp(ExpireAfterDays, MinExpireDays, MaxExpireDays);
            if (Hotkey is null || Hotkey.VirtualKey <= 0 || Hotkey.VirtualKey > 0xFE)
            {
                Hotkey = HotkeyBinding.Default;
            }

            if (!Enum.IsDefined(SearchMode))
            {
                SearchMode = SearchMode.Simple;
            }

            return this;
        }

        public AppSettings Clone() => new()
        {
            Hotkey = Hotkey,
            MaxEntries = MaxEntries,
            ExpireEnabled = ExpireEnabled,
            ExpireAfterDays = ExpireAfterDays,
            SearchMode = SearchMode,
        };
    }

    /// <summary>Loads and saves <see cref="AppSettings"/> as a JSON file.</summary>
    public static class SettingsStore
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
        };

        /// <summary>Reads the settings file. A missing or unreadable file gives the defaults.</summary>
        public static AppSettings Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options);
                    if (settings is not null)
                    {
                        return settings.Normalize();
                    }
                }
            }
            catch (JsonException)
            {
                // Fall back to defaults; the next save rewrites the file.
            }

            return new AppSettings();
        }

        /// <summary>Writes the settings to a temporary file first, then replaces the old file.</summary>
        public static void Save(string path, AppSettings settings)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
            File.Move(temp, path, overwrite: true);
        }
    }
}

// ================================================================================================
// INTEROP: Win32 functions
// ================================================================================================

// ---- NativeMethods.cs ----------------------------------------------------------------------------
namespace NetClipboardV2.Interop
{
    using System.Runtime.InteropServices;

    /// <summary>Win32 functions used for the clipboard, hotkey, focus, caret and key presses.</summary>
    internal static class NativeMethods
    {
        public const int WM_HOTKEY = 0x0312;
        public const int WM_CLIPBOARDUPDATE = 0x031D;
        public static readonly IntPtr HWND_MESSAGE = new(-3);

        public const uint CF_TEXT = 1;
        public const uint CF_DIB = 8;
        public const uint CF_UNICODETEXT = 13;
        public const uint CF_HDROP = 15;

        public const uint GMEM_MOVEABLE = 0x0002;
        public const uint GMEM_ZEROINIT = 0x0040;
        public const uint MOD_NOREPEAT = 0x4000;

        public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        public const uint WINEVENT_OUTOFCONTEXT = 0x0000;

        public const uint MONITOR_DEFAULTTONEAREST = 2;
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;

        public const uint INPUT_KEYBOARD = 1;
        public const uint KEYEVENTF_KEYUP = 0x0002;
        public const ushort VK_RETURN = 0x0D;
        public const ushort VK_SHIFT = 0x10;
        public const ushort VK_CONTROL = 0x11;
        public const ushort VK_MENU = 0x12;
        public const ushort VK_LWIN = 0x5B;
        public const ushort VK_RWIN = 0x5C;
        public const ushort VK_V = 0x56;
        public const uint MAPVK_VK_TO_CHAR = 2;

        public delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct GUITHREADINFO
        {
            public int cbSize;
            public uint flags;
            public IntPtr hwndActive;
            public IntPtr hwndFocus;
            public IntPtr hwndCapture;
            public IntPtr hwndMenuOwner;
            public IntPtr hwndMoveSize;
            public IntPtr hwndCaret;
            public RECT rcCaret;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public InputUnion u;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi; // largest member; sets the union's size
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        // Clipboard
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool AddClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool OpenClipboard(IntPtr hWndNewOwner);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool CloseClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool EmptyClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr GetClipboardData(uint uFormat);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

        [DllImport("user32.dll")]
        public static extern bool IsClipboardFormatAvailable(uint format);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint EnumClipboardFormats(uint format);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern uint RegisterClipboardFormat(string lpszFormat);

        [DllImport("user32.dll")]
        public static extern uint GetClipboardSequenceNumber();

        // Global memory
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr GlobalLock(IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GlobalUnlock(IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern UIntPtr GlobalSize(IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr GlobalFree(IntPtr hMem);

        // Hotkey
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        // Windows, focus and caret
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        /// <summary>
        /// Brings a window to the front. Windows often refuses SetForegroundWindow from a background app;
        /// briefly attaching to the current foreground thread's input (as Ditto does) makes it reliable.
        /// </summary>
        public static bool ForceForeground(IntPtr hwnd)
        {
            var foregroundThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
            var ownThread = GetCurrentThreadId();
            var attached = foregroundThread != 0 && foregroundThread != ownThread && AttachThreadInput(foregroundThread, ownThread, true);
            try
            {
                BringWindowToTop(hwnd);
                return SetForegroundWindow(hwnd);
            }
            finally
            {
                if (attached)
                {
                    AttachThreadInput(foregroundThread, ownThread, false);
                }
            }
        }

        /// <summary>
        /// Last resort when Windows refuses to hand over focus: an Alt key press lifts the foreground lock.
        /// Only used when <see cref="ForceForeground"/> fails.
        /// </summary>
        public static bool SetForegroundWithAltNudge(IntPtr hwnd)
        {
            var size = Marshal.SizeOf<INPUT>();
            SendInput(1, [KeyInput(VK_MENU, up: false)], size);
            var result = ForceForeground(hwnd);
            SendInput(1, [KeyInput(VK_MENU, up: true)], size);
            return result;
        }

        public static INPUT KeyInput(ushort key, bool up) => new()
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion { ki = new KEYBDINPUT { wVk = key, dwFlags = up ? KEYEVENTF_KEYUP : 0 } },
        };

        // Low-level mouse hook (for closing the popup when the user clicks outside it)
        public const int WH_MOUSE_LL = 14;
        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_RBUTTONDOWN = 0x0204;
        public const int WM_MBUTTONDOWN = 0x0207;
        public const int WM_XBUTTONDOWN = 0x020B;
        public const uint GA_ROOT = 2;

        public delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string? lpModuleName);

        [DllImport("user32.dll")]
        public static extern IntPtr WindowFromPoint(POINT point);

        [DllImport("user32.dll")]
        public static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

        /// <summary>The window's class name, e.g. "Notepad" or "Shell_TrayWnd" (for the log; never window text).</summary>
        public static string GetClassNameOf(IntPtr hwnd)
        {
            var buffer = new char[256];
            var length = GetClassName(hwnd, buffer, buffer.Length);
            return new string(buffer, 0, length);
        }

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, char[] className, int maxCount);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

        [DllImport("user32.dll")]
        public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("user32.dll")]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventProc lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        // Keyboard
        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern uint MapVirtualKey(uint uCode, uint uMapType);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        // Shutdown behaviour (per process, no admin needed)
        public const uint ShutdownLevelDefault = 0x280;
        public const uint SHUTDOWN_NORETRY = 0x1;

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool SetProcessShutdownParameters(uint dwLevel, uint dwFlags);
    }
}

// ================================================================================================
// SERVICES: clipboard, hotkey, focus, paste, tray, startup, log
// ================================================================================================

// ---- Log.cs --------------------------------------------------------------------------------------
namespace NetClipboardV2.Services
{
    using System.IO;

    /// <summary>A small text log in the data folder. Never logs clip contents, only what happened.</summary>
    internal static class Log
    {
        private const long MaxSize = 1024 * 1024;
        private static readonly object Gate = new();
        private static string? _path;

        public static void Initialize(string directory)
        {
            _path = Path.Combine(directory, "log.txt");
            try
            {
                if (File.Exists(_path) && new FileInfo(_path).Length > MaxSize)
                {
                    File.Move(_path, _path + ".old", overwrite: true);
                }
            }
            catch (IOException)
            {
            }
        }

        public static void Info(string message) => Write("INFO", message);

        public static void Error(string message, Exception? ex = null) =>
            Write("ERROR", ex is null ? message : $"{message}: {ex}");

        private static void Write(string level, string message)
        {
            if (_path is null)
            {
                return;
            }

            lock (Gate)
            {
                try
                {
                    File.AppendAllText(_path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {message}{Environment.NewLine}");
                }
                catch (IOException)
                {
                }
            }
        }
    }
}

// ---- MessageWindow.cs ----------------------------------------------------------------------------
namespace NetClipboardV2.Services
{
    using System.Windows.Interop;
    using NetClipboardV2.Core;
    using static NetClipboardV2.Interop.NativeMethods;

    /// <summary>
    /// A hidden message-only window that receives clipboard-change notifications and the global hotkey.
    /// </summary>
    internal sealed class MessageWindow : IDisposable
    {
        private const int HotkeyId = 1;
        private readonly HwndSource _source;
        private bool _hotkeyRegistered;

        public MessageWindow()
        {
            _source = new HwndSource(new HwndSourceParameters("NetClipboardV2Messages")
            {
                ParentWindow = HWND_MESSAGE,
                WindowStyle = 0,
            });
            _source.AddHook(WndProc);
            if (!AddClipboardFormatListener(Handle))
            {
                throw new InvalidOperationException("Couldn't start listening to the clipboard.");
            }
        }

        public IntPtr Handle => _source.Handle;

        public event Action? ClipboardUpdated;
        public event Action? HotkeyPressed;

        /// <summary>Registers the global hotkey, replacing any previous one. False if another app already uses it.</summary>
        public bool RegisterHotkey(HotkeyBinding hotkey)
        {
            UnregisterHotkey();
            _hotkeyRegistered = RegisterHotKey(Handle, HotkeyId, (uint)hotkey.Modifiers | MOD_NOREPEAT, (uint)hotkey.VirtualKey);
            return _hotkeyRegistered;
        }

        public void UnregisterHotkey()
        {
            if (_hotkeyRegistered)
            {
                UnregisterHotKey(Handle, HotkeyId);
                _hotkeyRegistered = false;
            }
        }

        public void Dispose()
        {
            UnregisterHotkey();
            RemoveClipboardFormatListener(Handle);
            _source.RemoveHook(WndProc);
            _source.Dispose();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            switch (msg)
            {
                case WM_CLIPBOARDUPDATE:
                    ClipboardUpdated?.Invoke();
                    handled = true;
                    break;
                case WM_HOTKEY when wParam.ToInt32() == HotkeyId:
                    HotkeyPressed?.Invoke();
                    handled = true;
                    break;
            }

            return IntPtr.Zero;
        }
    }
}

// ---- ClipboardAccess.cs --------------------------------------------------------------------------
namespace NetClipboardV2.Services
{
    using System.Runtime.InteropServices;
    using System.Text;
    using NetClipboardV2.Core;
    using static NetClipboardV2.Interop.NativeMethods;

    internal enum ReadStatus
    {
        Ok,
        Busy,
        Ignored,
        Empty,
    }

    /// <summary>
    /// Reads and writes the raw bytes of the saved clipboard formats with the Win32 clipboard API,
    /// so clips are restored exactly as they were copied.
    /// </summary>
    internal sealed class ClipboardAccess(IntPtr owner)
    {
        private const int OpenAttempts = 10;

        private readonly Dictionary<string, uint> _formatIds = ClipFormatNames.Defaults.ToDictionary(
            name => name,
            name => name switch
            {
                ClipFormatNames.UnicodeText => CF_UNICODETEXT,
                ClipFormatNames.Text => CF_TEXT,
                ClipFormatNames.FileDrop => CF_HDROP,
                ClipFormatNames.Dib => CF_DIB,
                _ => RegisterClipboardFormat(name),
            });

        // Markers that apps (password managers, other clipboard tools) set to say "don't record this".
        private readonly uint _viewerIgnore = RegisterClipboardFormat("Clipboard Viewer Ignore");
        private readonly uint _excludeFromMonitor = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
        private readonly uint _canIncludeInHistory = RegisterClipboardFormat("CanIncludeInClipboardHistory");

        /// <summary>The clipboard sequence number right after this app last wrote to the clipboard.</summary>
        public uint LastWriteSequence { get; private set; }

        public static uint CurrentSequence => GetClipboardSequenceNumber();

        /// <summary>Reads the saved formats from the clipboard, in the order the copying app put them there.</summary>
        public ReadStatus TryRead(out List<ClipFormatData> formats)
        {
            formats = [];
            if (!Open())
            {
                return ReadStatus.Busy;
            }

            try
            {
                if (IsClipboardFormatAvailable(_viewerIgnore) || IsClipboardFormatAvailable(_excludeFromMonitor)
                    || IsMarkedNotForHistory())
                {
                    return ReadStatus.Ignored;
                }

                var wanted = _formatIds.ToDictionary(pair => pair.Value, pair => pair.Key);
                var order = new List<uint>();
                for (var id = EnumClipboardFormats(0); id != 0; id = EnumClipboardFormats(id))
                {
                    if (wanted.ContainsKey(id) && !order.Contains(id))
                    {
                        order.Add(id);
                    }
                }

                order.AddRange(wanted.Keys.Where(id => !order.Contains(id) && IsClipboardFormatAvailable(id)));

                foreach (var id in order)
                {
                    var data = ReadGlobal(GetClipboardData(id));
                    if (data is { Length: > 0 })
                    {
                        formats.Add(new ClipFormatData(wanted[id], data));
                    }
                }

                return formats.Count > 0 ? ReadStatus.Ok : ReadStatus.Empty;
            }
            finally
            {
                CloseClipboard();
            }
        }

        /// <summary>Replaces the clipboard with the given formats. This app's own write is not captured again.</summary>
        public bool Write(IReadOnlyList<ClipFormatData> formats)
        {
            if (!Open())
            {
                Log.Error("Couldn't open the clipboard to paste.");
                return false;
            }

            try
            {
                EmptyClipboard();
                foreach (var format in formats)
                {
                    var id = _formatIds.TryGetValue(format.Format, out var known) ? known : RegisterClipboardFormat(format.Format);
                    var handle = WriteGlobal(format.Data);
                    if (handle != IntPtr.Zero && SetClipboardData(id, handle) == IntPtr.Zero)
                    {
                        GlobalFree(handle);
                    }
                }
            }
            finally
            {
                CloseClipboard();
                LastWriteSequence = GetClipboardSequenceNumber();
            }

            return true;
        }

        public bool WriteText(string text) =>
            Write([new ClipFormatData(ClipFormatNames.UnicodeText, Encoding.Unicode.GetBytes(text + "\0"))]);

        private bool Open()
        {
            // Another app may have the clipboard open for a moment; try again briefly.
            for (var attempt = 0; attempt < OpenAttempts; attempt++)
            {
                if (OpenClipboard(owner))
                {
                    return true;
                }

                Thread.Sleep(20);
            }

            return false;
        }

        private bool IsMarkedNotForHistory()
        {
            if (!IsClipboardFormatAvailable(_canIncludeInHistory))
            {
                return false;
            }

            var data = ReadGlobal(GetClipboardData(_canIncludeInHistory));
            return data is { Length: >= 4 } && BitConverter.ToInt32(data, 0) == 0;
        }

        private static byte[]? ReadGlobal(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
            {
                return null;
            }

            var size = (long)GlobalSize(handle).ToUInt64();
            if (size <= 0 || size > int.MaxValue)
            {
                return null;
            }

            var pointer = GlobalLock(handle);
            if (pointer == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var data = new byte[size];
                Marshal.Copy(pointer, data, 0, data.Length);
                return data;
            }
            finally
            {
                GlobalUnlock(handle);
            }
        }

        private static IntPtr WriteGlobal(byte[] data)
        {
            // Zero-filled: Windows may round the block up, and some apps read up to the block size
            // instead of stopping at the text's terminator, which would show leftover bytes as junk characters.
            var handle = GlobalAlloc(GMEM_MOVEABLE | GMEM_ZEROINIT, (UIntPtr)Math.Max(data.Length, 1));
            if (handle == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            var pointer = GlobalLock(handle);
            if (pointer == IntPtr.Zero)
            {
                GlobalFree(handle);
                return IntPtr.Zero;
            }

            Marshal.Copy(data, 0, pointer, data.Length);
            GlobalUnlock(handle);
            return handle;
        }
    }
}

// ---- PasteTarget.cs ------------------------------------------------------------------------------
namespace NetClipboardV2.Services
{
    using static NetClipboardV2.Interop.NativeMethods;

    /// <summary>
    /// Decides which window a paste goes to: only the app window that was in front when the hotkey was
    /// pressed (like Win+V). The desktop, the taskbar, this app and minimized windows don't count; in those
    /// cases a clip is only put on the clipboard.
    /// </summary>
    internal static class PasteTarget
    {
        private static readonly HashSet<string> NotPasteTargets = new(StringComparer.Ordinal)
        {
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd",
            "NotifyIconOverflowWindow",
            "TopLevelWindowForOverflowXamlIsland",
            "Progman",
            "WorkerW",
        };

        /// <summary>The window in front right now if a clip can be pasted into it, otherwise <see cref="IntPtr.Zero"/>.</summary>
        public static IntPtr FromForegroundWindow()
        {
            var hwnd = GetForegroundWindow();
            return IsPasteTarget(hwnd) ? hwnd : IntPtr.Zero;
        }

        /// <summary>True if the window still exists, belongs to another app and isn't minimized, the desktop or the taskbar.</summary>
        public static bool IsPasteTarget(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || IsIconic(hwnd))
            {
                return false;
            }

            GetWindowThreadProcessId(hwnd, out var processId);
            return processId != (uint)Environment.ProcessId && !NotPasteTargets.Contains(GetClassNameOf(hwnd));
        }
    }
}

// ---- PasteSender.cs ------------------------------------------------------------------------------
namespace NetClipboardV2.Services
{
    using System.Runtime.InteropServices;
    using static NetClipboardV2.Interop.NativeMethods;

    /// <summary>Brings the target app back to the front and presses Ctrl+V in it.</summary>
    internal static class PasteSender
    {
        private static readonly ushort[] KeysToRelease = [VK_SHIFT, VK_CONTROL, VK_MENU, VK_LWIN, VK_RWIN, VK_RETURN];

        /// <summary>
        /// Returns false, leaving the clip only on the clipboard, if there is no target, or it was closed or
        /// minimized meanwhile (minimized windows are never restored), or it wouldn't come to the front.
        /// </summary>
        public static async Task<bool> PasteIntoAsync(IntPtr target)
        {
            if (!PasteTarget.IsPasteTarget(target))
            {
                Log.Info("No window to paste into; the clip is on the clipboard only.");
                return false;
            }

            ForceForeground(target);
            var deadline = Environment.TickCount64 + 500;
            while (GetForegroundWindow() != target && Environment.TickCount64 < deadline)
            {
                await Task.Delay(10);
            }

            if (GetForegroundWindow() != target)
            {
                Log.Info("Paste skipped: the target window didn't come to the front.");
                return false;
            }

            // Wait for the user to let go of Shift/Enter etc., or the target would see Ctrl+Shift+V.
            deadline = Environment.TickCount64 + 1000;
            while (KeysToRelease.Any(IsDown) && Environment.TickCount64 < deadline)
            {
                await Task.Delay(10);
            }

            await Task.Delay(30); // let the target finish activating

            var inputs = new List<INPUT>();
            foreach (var key in KeysToRelease.Where(IsDown))
            {
                inputs.Add(KeyInput(key, up: true)); // still held: release it so it doesn't combine with Ctrl+V
            }

            inputs.Add(KeyInput(VK_CONTROL, up: false));
            inputs.Add(KeyInput(VK_V, up: false));
            inputs.Add(KeyInput(VK_V, up: true));
            inputs.Add(KeyInput(VK_CONTROL, up: true));
            var sent = SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
            if (sent != inputs.Count)
            {
                Log.Error($"SendInput sent {sent} of {inputs.Count} key events (error {Marshal.GetLastWin32Error()}).");
                return false;
            }

            return true;
        }

        private static bool IsDown(ushort key) => (GetAsyncKeyState(key) & 0x8000) != 0;
    }
}

// ---- WindowPlacement.cs --------------------------------------------------------------------------
namespace NetClipboardV2.Services
{
    using System.Runtime.InteropServices;
    using static NetClipboardV2.Interop.NativeMethods;

    /// <summary>Finds where to open the history window and keeps it fully on screen. Works in physical pixels.</summary>
    internal static class WindowPlacement
    {
        /// <summary>
        /// The bottom-left of the text caret in <paramref name="foreground"/>, in screen pixels,
        /// or the mouse position when the app doesn't expose its caret (many browsers and Electron apps don't).
        /// </summary>
        public static POINT GetAnchor(IntPtr foreground)
        {
            if (foreground != IntPtr.Zero)
            {
                var thread = GetWindowThreadProcessId(foreground, out _);
                var info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
                if (GetGUIThreadInfo(thread, ref info) && info.hwndCaret != IntPtr.Zero && !IsEmpty(info.rcCaret))
                {
                    var point = new POINT { X = info.rcCaret.Left, Y = info.rcCaret.Bottom };
                    if (ClientToScreen(info.hwndCaret, ref point))
                    {
                        return point;
                    }
                }
            }

            GetCursorPos(out var cursor);
            return cursor;
        }

        /// <summary>Moves the window so its top-left is just below the anchor, then pulls it back inside the monitor's work area.</summary>
        public static void PlaceNear(IntPtr window, POINT anchor)
        {
            GetWindowRect(window, out var rect);
            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;

            var monitor = MonitorFromPoint(anchor, MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(monitor, ref info))
            {
                return;
            }

            var work = info.rcWork;
            var x = Math.Clamp(anchor.X, work.Left, Math.Max(work.Left, work.Right - width));
            var y = anchor.Y + 4;
            if (y + height > work.Bottom)
            {
                y = Math.Max(work.Top, anchor.Y - height - 24); // not enough room below: open above the caret
            }

            SetWindowPos(window, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        }

        /// <summary>Pulls the window back inside the work area of the monitor it's on (after a DPI change resized it).</summary>
        public static void KeepOnScreen(IntPtr window)
        {
            GetWindowRect(window, out var rect);
            var center = new POINT { X = (rect.Left + rect.Right) / 2, Y = (rect.Top + rect.Bottom) / 2 };
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(MonitorFromPoint(center, MONITOR_DEFAULTTONEAREST), ref info))
            {
                return;
            }

            var work = info.rcWork;
            var x = Math.Clamp(rect.Left, work.Left, Math.Max(work.Left, work.Right - (rect.Right - rect.Left)));
            var y = Math.Clamp(rect.Top, work.Top, Math.Max(work.Top, work.Bottom - (rect.Bottom - rect.Top)));
            if (x != rect.Left || y != rect.Top)
            {
                SetWindowPos(window, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            }
        }

        private static bool IsEmpty(RECT r) => r.Left == 0 && r.Top == 0 && r.Right == 0 && r.Bottom == 0;
    }
}

// ---- OutsideClickWatcher.cs ----------------------------------------------------------------------
namespace NetClipboardV2.Services
{
    using System.Runtime.InteropServices;
    using System.Windows.Threading;
    using static NetClipboardV2.Interop.NativeMethods;

    /// <summary>
    /// Reports mouse clicks that land outside this app's windows, using a low-level mouse hook
    /// (per-user, no admin needed). It works even when the popup doesn't have focus, so a click
    /// elsewhere always closes it. The hook only runs between <see cref="Start"/> and <see cref="Stop"/>,
    /// and clicks are passed on to the app that was clicked as normal.
    /// </summary>
    internal sealed class OutsideClickWatcher(Dispatcher dispatcher, Action onOutsideClick) : IDisposable
    {
        private readonly uint _ownProcessId = (uint)Environment.ProcessId;
        private LowLevelMouseProc? _callback; // kept in a field so the GC doesn't collect it while hooked
        private IntPtr _hook;

        public void Start()
        {
            if (_hook != IntPtr.Zero)
            {
                return;
            }

            _callback ??= HookProc;
            _hook = SetWindowsHookEx(WH_MOUSE_LL, _callback, GetModuleHandle(null), 0);
            if (_hook == IntPtr.Zero)
            {
                Log.Error($"Couldn't watch for clicks outside the popup (error {Marshal.GetLastWin32Error()}).");
            }
        }

        public void Stop()
        {
            if (_hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hook);
                _hook = IntPtr.Zero;
            }
        }

        public void Dispose() => Stop();

        private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            // Keep this quick: Windows waits for it before delivering the click.
            try
            {
                if (nCode >= 0 && (int)wParam is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_XBUTTONDOWN)
                {
                    var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                    var root = GetAncestor(WindowFromPoint(info.pt), GA_ROOT);
                    GetWindowThreadProcessId(root, out var processId);
                    if (processId != _ownProcessId)
                    {
                        // Clicks on the popup, its right-click menu or its dialogs belong to this app and are ignored.
                        dispatcher.BeginInvoke(onOutsideClick);
                    }
                }
            }
            catch (Exception ex)
            {
                // Windows calls this directly; an exception escaping here would crash the app without a log entry.
                Log.Error("Error in the outside-click watcher", ex);
            }

            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }
    }
}

// ---- ThumbnailFactory.cs -------------------------------------------------------------------------
namespace NetClipboardV2.Services
{
    using System.IO;
    using System.Windows.Media;
    using System.Windows.Media.Imaging;
    using NetClipboardV2.Core;

    /// <summary>Makes the small PNG preview stored with image clips, and turns stored previews back into images.</summary>
    internal static class ThumbnailFactory
    {
        private const double MaxWidth = 240;
        private const double MaxHeight = 120;

        public static byte[]? Create(IReadOnlyList<ClipFormatData> formats)
        {
            var source = ClipContent.Find(formats, ClipFormatNames.Png)?.Data;
            if (source is null && ClipContent.Find(formats, ClipFormatNames.Dib) is { } dib)
            {
                source = DibConverter.ToBmpFile(dib.Data);
            }

            if (source is null)
            {
                return null;
            }

            try
            {
                using var input = new MemoryStream(source);
                var frame = BitmapDecoder.Create(input, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
                var scale = Math.Min(1.0, Math.Min(MaxWidth / frame.PixelWidth, MaxHeight / frame.PixelHeight));
                BitmapSource scaled = scale < 1.0 ? new TransformedBitmap(frame, new ScaleTransform(scale, scale)) : frame;

                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(scaled));
                using var output = new MemoryStream();
                encoder.Save(output);
                return output.ToArray();
            }
            catch (Exception ex) when (ex is NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException or OverflowException)
            {
                Log.Error("Couldn't make an image preview", ex);
                return null;
            }
        }

        public static ImageSource? Load(byte[]? png)
        {
            if (png is null)
            {
                return null;
            }

            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = new MemoryStream(png);
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch (Exception ex) when (ex is NotSupportedException or FileFormatException)
            {
                return null;
            }
        }
    }
}

// ---- StartupRegistration.cs ----------------------------------------------------------------------
namespace NetClipboardV2.Services
{
    using Microsoft.Win32;

    /// <summary>
    /// "Run at startup" through HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
    /// This is per-user and needs no admin rights.
    /// </summary>
    internal static class StartupRegistration
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "NetClipboardV2";

        public static bool IsEnabled()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(ValueName) is string;
        }

        public static void SetEnabled(bool enabled)
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (enabled)
            {
                key.SetValue(ValueName, Command);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }

        /// <summary>If startup is on but points at an older copy (e.g. after a rebuild elsewhere), point it at this one.</summary>
        public static void RefreshPathIfEnabled()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key?.GetValue(ValueName) is string current && !string.Equals(current, Command, StringComparison.OrdinalIgnoreCase))
            {
                key.SetValue(ValueName, Command);
                Log.Info("Updated the startup entry to this copy of the app.");
            }
        }

        private static string Command => $"\"{Environment.ProcessPath}\"";
    }
}

// ---- KeyNames.cs ---------------------------------------------------------------------------------
namespace NetClipboardV2.Services
{
    using System.Windows.Input;
    using NetClipboardV2.Core;
    using static NetClipboardV2.Interop.NativeMethods;

    /// <summary>Turns a hotkey into readable text such as "Ctrl + `".</summary>
    internal static class KeyNames
    {
        public static string Describe(HotkeyBinding hotkey)
        {
            var parts = new List<string>();
            if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
            if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
            if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
            if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Windows)) parts.Add("Win");
            parts.Add(KeyName(hotkey.VirtualKey));
            return string.Join(" + ", parts);
        }

        private static string KeyName(int virtualKey)
        {
            var key = KeyInterop.KeyFromVirtualKey(virtualKey);
            if (key is >= Key.F1 and <= Key.F24 or >= Key.A and <= Key.Z)
            {
                return key.ToString();
            }

            // Punctuation and digits: show the character this keyboard layout produces.
            var character = (char)(MapVirtualKey((uint)virtualKey, MAPVK_VK_TO_CHAR) & 0xFFFF);
            return character > ' ' ? char.ToUpperInvariant(character).ToString() : key.ToString();
        }
    }
}

// ---- TrayIcon.cs ---------------------------------------------------------------------------------
namespace NetClipboardV2.Services
{
    using System.Drawing;
    using System.Drawing.Drawing2D;
    using System.Drawing.Text;
    using System.Windows.Forms;
    using static NetClipboardV2.Interop.NativeMethods;

    /// <summary>The notification-area icon with its menu. The icon is drawn in code, so the source has no image files.</summary>
    internal sealed class TrayIcon : IDisposable
    {
        private readonly NotifyIcon _icon;
        private readonly IntPtr _iconHandle;

        public TrayIcon(Action showHistory, Action showSettings, Action exit)
        {
            var size = SystemInformation.SmallIconSize.Width;
            using var bitmap = DrawIcon(Math.Max(16, size));
            _iconHandle = bitmap.GetHicon();

            var menu = new ContextMenuStrip();
            menu.Items.Add("Show history", null, (_, _) => showHistory());
            menu.Items.Add("Settings…", null, (_, _) => showSettings());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, (_, _) => exit());

            _icon = new NotifyIcon
            {
                Icon = Icon.FromHandle(_iconHandle),
                Text = "NetClipboardV2",
                ContextMenuStrip = menu,
                Visible = true,
            };
            _icon.MouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    showHistory();
                }
            };
        }

        public void ShowBalloon(string title, string text, bool warning = false) =>
            _icon.ShowBalloonTip(5000, title, text, warning ? ToolTipIcon.Warning : ToolTipIcon.Info);

        public void Dispose()
        {
            _icon.Visible = false;
            _icon.ContextMenuStrip?.Dispose();
            _icon.Dispose();
            DestroyIcon(_iconHandle);
        }

        private static Bitmap DrawIcon(int size)
        {
            var bitmap = new Bitmap(size, size);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            graphics.Clear(Color.Transparent);

            using var background = new SolidBrush(Color.FromArgb(0, 103, 192));
            var radius = size / 4f;
            using var path = new GraphicsPath();
            path.AddArc(0, 0, radius * 2, radius * 2, 180, 90);
            path.AddArc(size - 1 - radius * 2, 0, radius * 2, radius * 2, 270, 90);
            path.AddArc(size - 1 - radius * 2, size - 1 - radius * 2, radius * 2, radius * 2, 0, 90);
            path.AddArc(0, size - 1 - radius * 2, radius * 2, radius * 2, 90, 90);
            path.CloseFigure();
            graphics.FillPath(background, path);

            using var font = new Font("Segoe UI", size * 0.62f, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            graphics.DrawString("N", font, Brushes.White, new RectangleF(0, 0, size, size + 1), format);
            return bitmap;
        }
    }
}

// ================================================================================================
// VIEWS: history popup, settings and description windows (layouts are in the .xaml files)
// ================================================================================================

// ---- ClipItem.cs ---------------------------------------------------------------------------------
namespace NetClipboardV2.Views
{
    using System.Windows.Media;
    using NetClipboardV2.Core;

    /// <summary>One row of the history list.</summary>
    public sealed class ClipItem(ClipSummary summary, Func<ClipSummary, ImageSource?> loadThumbnail)
    {
        private const int ToolTipLength = 1500;
        private ImageSource? _thumbnail;
        private bool _thumbnailLoaded;

        public ClipSummary Summary => summary;
        public long Id => summary.Id;
        public string Title => summary.Title;
        public bool CanPastePlainText => summary.CanPastePlainText;

        /// <summary>Shows the row's "Actual Text" button: only when it pastes something different from the default.</summary>
        public bool OfferActualText => summary.OfferActualText;
        public bool HasThumbnail => summary.Thumbnail is not null;

        /// <summary>A short label for clips that aren't plain text, e.g. "Files".</summary>
        public string KindLabel => summary.Kind switch
        {
            ClipKind.Files => "Files",
            ClipKind.Image when summary.Thumbnail is null => "Image",
            ClipKind.Other => "Rich",
            _ => string.Empty,
        };

        public bool HasKindLabel => KindLabel.Length > 0;

        public ImageSource? Thumbnail
        {
            get
            {
                if (!_thumbnailLoaded)
                {
                    _thumbnail = loadThumbnail(summary);
                    _thumbnailLoaded = true;
                }

                return _thumbnail;
            }
        }

        public string ToolTipText
        {
            get
            {
                var body = summary.Text ?? summary.Title;
                if (body.Length > ToolTipLength)
                {
                    body = body[..ToolTipLength] + "…";
                }

                if (!string.IsNullOrWhiteSpace(summary.Description) && summary.Text is not null)
                {
                    body = summary.Description + "\n\n" + body;
                }

                return $"{body}\n\nCopied {summary.CreatedUtc.LocalDateTime:g} · last used {summary.LastUsedUtc.LocalDateTime:g}";
            }
        }
    }
}

// ---- PopupWindow.xaml.cs -------------------------------------------------------------------------
namespace NetClipboardV2.Views
{
    using System.ComponentModel;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Input;
    using System.Windows.Interop;
    using System.Windows.Media;
    using System.Windows.Threading;
    using NetClipboardV2.Core;
    using NetClipboardV2.Services;
    using static NetClipboardV2.Interop.NativeMethods;

    /// <summary>
    /// The clipboard history window opened with the hotkey. Enter or double-click pastes the selected clip as
    /// plain text (clips without text, such as images, paste their original content instead). Shift+Enter,
    /// Shift+double-click or the row's "Actual Text" button pastes the original, with its formatting.
    /// </summary>
    public partial class PopupWindow : Window
    {
        private const string KeyHelp = "Enter paste plain text · Shift+Enter actual text · Del delete · F2 describe";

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

        /// <summary>
        /// Pastes as plain text by default, or the original content (with formatting) when
        /// <paramref name="actualText"/> is true. A clip without text (an image) always pastes its original.
        /// </summary>
        private async void Paste(ClipItem? item, bool actualText)
        {
            if (item is null)
            {
                return;
            }

            var plainText = !actualText && item.CanPastePlainText;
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
                    Paste(Selected, actualText: Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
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
                Paste(item, actualText: Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                e.Handled = true;
            }
        }

        private void OnActualTextClick(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { DataContext: ClipItem item })
            {
                ClipList.SelectedItem = item;
                Paste(item, actualText: true);
            }
        }

        private void OnMenuPastePlain(object sender, RoutedEventArgs e) => Paste(ItemOf(sender), actualText: false);

        private void OnMenuPasteActual(object sender, RoutedEventArgs e) => Paste(ItemOf(sender), actualText: true);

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
}

// ---- SettingsWindow.xaml.cs ----------------------------------------------------------------------
namespace NetClipboardV2.Views
{
    using System.Diagnostics;
    using System.Windows;
    using System.Windows.Input;
    using NetClipboardV2.Core;
    using NetClipboardV2.Services;

    public partial class SettingsWindow : Window
    {
        private readonly App _app;
        private HotkeyBinding _hotkey;

        internal SettingsWindow(App app)
        {
            _app = app;
            InitializeComponent();

            var settings = app.Settings;
            _hotkey = settings.Hotkey;
            HotkeyBox.Text = KeyNames.Describe(_hotkey);
            MaxEntriesBox.Text = settings.MaxEntries.ToString();
            ExpireCheck.IsChecked = settings.ExpireEnabled;
            ExpireDaysBox.Text = settings.ExpireAfterDays.ToString();
            SearchModeBox.SelectedIndex = (int)settings.SearchMode;
            StartupCheck.IsChecked = StartupRegistration.IsEnabled();
            DataFolderText.Text = app.DataDirectory;
        }

        private void OnHotkeyKeyDown(object sender, KeyEventArgs e)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            var modifiers = ToHotkeyModifiers(Keyboard.Modifiers);

            // Let Tab and Esc work normally when pressed on their own.
            if (modifiers == HotkeyModifiers.None && key is Key.Tab or Key.Escape)
            {
                return;
            }

            e.Handled = true;
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt
                or Key.LWin or Key.RWin)
            {
                return; // wait for the main key
            }

            if (modifiers == HotkeyModifiers.None && key is not (>= Key.F1 and <= Key.F24))
            {
                ShowError("Use at least one of Ctrl, Alt, Shift or Win with the key (or a function key on its own).");
                return;
            }

            _hotkey = new HotkeyBinding(modifiers, KeyInterop.VirtualKeyFromKey(key));
            HotkeyBox.Text = KeyNames.Describe(_hotkey);
            ShowError(null);
        }

        // While recording, turn the current hotkey off so pressing it here doesn't open the history.
        private void OnHotkeyFocus(object sender, KeyboardFocusChangedEventArgs e) => _app.SuspendHotkey();

        private void OnHotkeyBlur(object sender, KeyboardFocusChangedEventArgs e) => _app.ResumeHotkey();

        protected override void OnClosed(EventArgs e)
        {
            _app.ResumeHotkey();
            base.OnClosed(e);
        }

        private void OnSave(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(MaxEntriesBox.Text.Trim(), out var maxEntries)
                || maxEntries < AppSettings.MinMaxEntries || maxEntries > AppSettings.MaxMaxEntries)
            {
                ShowError($"Number of clips must be between {AppSettings.MinMaxEntries} and {AppSettings.MaxMaxEntries:N0}.");
                return;
            }

            if (!int.TryParse(ExpireDaysBox.Text.Trim(), out var days)
                || days < AppSettings.MinExpireDays || days > AppSettings.MaxExpireDays)
            {
                ShowError($"Days must be between {AppSettings.MinExpireDays} and {AppSettings.MaxExpireDays}.");
                return;
            }

            var settings = new AppSettings
            {
                Hotkey = _hotkey,
                MaxEntries = maxEntries,
                ExpireEnabled = ExpireCheck.IsChecked == true,
                ExpireAfterDays = days,
                SearchMode = (SearchMode)Math.Max(0, SearchModeBox.SelectedIndex),
            };

            var error = _app.ApplySettings(settings, StartupCheck.IsChecked == true);
            if (error is not null)
            {
                ShowError(error);
                return;
            }

            Close();
        }

        private void OnOpenDataFolder(object sender, RoutedEventArgs e) =>
            Process.Start(new ProcessStartInfo { FileName = _app.DataDirectory, UseShellExecute = true });

        private void ShowError(string? message)
        {
            ErrorText.Text = message;
            ErrorText.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        }

        private static HotkeyModifiers ToHotkeyModifiers(ModifierKeys keys)
        {
            var result = HotkeyModifiers.None;
            if (keys.HasFlag(ModifierKeys.Control)) result |= HotkeyModifiers.Control;
            if (keys.HasFlag(ModifierKeys.Shift)) result |= HotkeyModifiers.Shift;
            if (keys.HasFlag(ModifierKeys.Alt)) result |= HotkeyModifiers.Alt;
            if (keys.HasFlag(ModifierKeys.Windows)) result |= HotkeyModifiers.Windows;
            return result;
        }
    }
}

// ---- DescriptionWindow.xaml.cs -------------------------------------------------------------------
namespace NetClipboardV2.Views
{
    using System.Windows;

    public partial class DescriptionWindow : Window
    {
        public DescriptionWindow(string? description)
        {
            InitializeComponent();
            DescriptionBox.Text = description ?? string.Empty;
            Loaded += (_, _) =>
            {
                DescriptionBox.Focus();
                DescriptionBox.SelectAll();
            };
        }

        public string Description => DescriptionBox.Text;

        private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
    }
}

// ================================================================================================
// APP: startup and wiring
// ================================================================================================

// ---- App.xaml.cs ---------------------------------------------------------------------------------
namespace NetClipboardV2
{
    using System.IO;
    using System.Security.Cryptography;
    using System.Windows;
    using System.Windows.Threading;
    using NetClipboardV2.Core;
    using NetClipboardV2.Services;
    using NetClipboardV2.Views;
    using Microsoft.Data.Sqlite;
    using static NetClipboardV2.Interop.NativeMethods;

    /// <summary>
    /// Starts everything and connects it: clipboard capture, the hotkey, the tray icon, the history window and pasting.
    /// The app has no main window; it lives in the notification area.
    /// </summary>
    public partial class App : Application
    {
        private const string AppName = "NetClipboardV2";

        private readonly DispatcherTimer _captureTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
        private readonly DispatcherTimer _retentionTimer = new() { Interval = TimeSpan.FromHours(1) };
        private Mutex? _singleInstance;
        private string _settingsPath = string.Empty;
        private MessageWindow? _messages;
        private ClipboardAccess? _clipboard;
        private TrayIcon? _tray;
        private PopupWindow? _popup;
        private SettingsWindow? _settingsWindow;
        private int _captureRetries;

        internal ClipStore Store { get; private set; } = null!;
        internal AppSettings Settings { get; private set; } = new();
        internal string DataDirectory { get; private set; } = string.Empty;
        internal bool IsExiting { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            DispatcherUnhandledException += OnUnhandledException;

            // Last-resort logging for errors that never reach the UI thread's handler above.
            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
                Log.Error($"Fatal error (the app is {(args.IsTerminating ? "closing" : "continuing")})",
                    args.ExceptionObject as Exception ?? new Exception(args.ExceptionObject?.ToString()));
            TaskScheduler.UnobservedTaskException += (_, args) =>
            {
                Log.Error("Unobserved error in a background task", args.Exception);
                args.SetObserved();
            };

            _singleInstance = new Mutex(initiallyOwned: true, @"Local\NetClipboardV2-SingleInstance", out var createdNew);
            if (!createdNew)
            {
                MessageBox.Show("NetClipboardV2 is already running. Look for its icon in the notification area.", AppName,
                    MessageBoxButton.OK, MessageBoxImage.Information);
                _singleInstance.Dispose();
                _singleInstance = null;
                Shutdown();
                return;
            }

            try
            {
                Start();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException
                or InvalidOperationException or CryptographicException)
            {
                Log.Error("Startup failed", ex);
                MessageBox.Show($"NetClipboardV2 couldn't start:\n\n{ex.Message}", AppName, MessageBoxButton.OK, MessageBoxImage.Error);
                ExitApp("startup failed");
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Cleanup();
            base.OnExit(e);
        }

        /// <summary>
        /// Windows is restarting, shutting down or signing out. Exit at once: while this process lives,
        /// Windows' text-input helper windows on its thread (CiceroUIWndFrame, MSCTFIME UI) answer "no" to
        /// the end-session query, and Windows then lists the app as preventing the restart.
        /// Clips are saved as they are copied, so nothing is lost.
        /// </summary>
        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            Log.Info($"Windows is ending the session ({e.ReasonSessionEnding}); exiting now.");
            IsExiting = true;
            _captureTimer.Stop();
            _retentionTimer.Stop();
            _messages?.Dispose(); // releases the hotkey and the clipboard listener
            _messages = null;
            // The tray icon is not removed here: that call goes to Explorer, which may itself be closing,
            // and could stall the exit. Windows removes the icon when the process ends.
            if (_singleInstance is not null)
            {
                _singleInstance.ReleaseMutex();
                _singleInstance.Dispose();
                _singleInstance = null;
            }

            Environment.Exit(0);
        }

        private void Start()
        {
            // NETCLIPBOARDV2_DATA_DIR lets you keep the database somewhere else (handy for testing).
            DataDirectory = Environment.GetEnvironmentVariable("NETCLIPBOARDV2_DATA_DIR") is { Length: > 0 } custom
                ? custom
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppName);
            Directory.CreateDirectory(DataDirectory);
            Log.Initialize(DataDirectory);
            Log.Info($"Starting {AppName} {typeof(App).Assembly.GetName().Version} from {Environment.ProcessPath}");

            // At restart/shutdown, let Windows end this background app without showing a
            // "this app is preventing restart" prompt for it. Default shutdown order (0x280).
            if (!SetProcessShutdownParameters(ShutdownLevelDefault, SHUTDOWN_NORETRY))
            {
                Log.Error($"Couldn't set shutdown parameters (error {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}).");
            }

            _settingsPath = Path.Combine(DataDirectory, "settings.json");
            var firstRun = !File.Exists(_settingsPath);
            Settings = SettingsStore.Load(_settingsPath);
            if (firstRun)
            {
                SettingsStore.Save(_settingsPath, Settings);
            }

            Store = new ClipStore(Path.Combine(DataDirectory, "clips.db"));
            if (!OpenHistory())
            {
                ExitApp("the history's key couldn't be unlocked");
                return;
            }

            ApplyRetention();

            _messages = new MessageWindow();
            _messages.ClipboardUpdated += OnClipboardUpdated;
            _messages.HotkeyPressed += () => ShowHistory(fromHotkey: true);
            _clipboard = new ClipboardAccess(_messages.Handle);
            _popup = new PopupWindow(this);
            _popup.Prewarm();
            _tray = new TrayIcon(() => ShowHistory(fromHotkey: false), ShowSettings, () => ExitApp("Exit chosen from the tray menu"));

            _captureTimer.Tick += OnCaptureTick;
            _retentionTimer.Tick += (_, _) => ApplyRetention();
            _retentionTimer.Start();

            try
            {
                StartupRegistration.RefreshPathIfEnabled();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                Log.Error("Couldn't check the startup entry", ex);
            }

            var hotkey = KeyNames.Describe(Settings.Hotkey);
            if (!_messages.RegisterHotkey(Settings.Hotkey))
            {
                Log.Error($"Hotkey {hotkey} is already in use.");
                _tray.ShowBalloon("Hotkey not available",
                    $"{hotkey} is already used by another app. Right-click the tray icon > Settings to pick another one.", warning: true);
                return;
            }

            Log.Info($"Hotkey {hotkey} registered.");
            if (firstRun)
            {
                _tray.ShowBalloon("NetClipboardV2 is running", $"Copy things as usual. Press {hotkey} to open your clipboard history.");
            }
        }

        /// <summary>
        /// Opens the saved history. If its key can't be unlocked, asks whether to start a new one; the old one is
        /// renamed, never deleted. Returns false when the user chooses to exit instead.
        /// </summary>
        private bool OpenHistory()
        {
            try
            {
                if (Store.Initialize())
                {
                    Log.Info("Deleted the old, unencrypted history and started a new, encrypted one.");
                }

                return true;
            }
            catch (KeyUnavailableException ex)
            {
                Log.Error("Couldn't unlock the clipboard history", ex);
                var answer = MessageBox.Show(
                    $"Your saved clipboard history can't be read. {ex.Message}\n\n"
                    + "This can happen after an administrator resets your password, or if the history came from another PC or "
                    + "Windows account. On a work PC it can be temporary: try connecting to your company network and signing in again.\n\n"
                    + "Start a new history? The old one is renamed and kept.\n\n"
                    + "Yes: start a new history\nNo: exit and change nothing",
                    AppName, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (answer != MessageBoxResult.Yes)
                {
                    return false;
                }

                Log.Info($"Kept the locked history as {Path.GetFileName(Store.SetAsideDatabase())}; starting a new one.");
                Store.Initialize();
                return true;
            }
        }

        /// <summary>Opens the history window, or closes it if the hotkey is pressed while it's already open.</summary>
        internal void ShowHistory(bool fromHotkey)
        {
            if (_popup is null)
            {
                return;
            }

            if (_popup.IsVisible)
            {
                if (fromHotkey && _popup.IsActive)
                {
                    _popup.Hide();
                }
                else
                {
                    Log.Info($"History already open; bringing it to the front: {_popup.TakeFocus()}.");
                }

                return;
            }

            // Paste only into the window that was in front when the hotkey was pressed. From the tray there is
            // none (the taskbar is in front), so the clip is just put on the clipboard.
            var target = fromHotkey ? PasteTarget.FromForegroundWindow() : IntPtr.Zero;
            var anchor = WindowPlacement.GetAnchor(fromHotkey ? GetForegroundWindow() : IntPtr.Zero);
            var activation = _popup.ShowFor(target, anchor);
            Log.Info($"Opened history ({(fromHotkey ? "hotkey" : "tray")}): {activation}; paste target {(target == IntPtr.Zero ? "none (clipboard only)" : "found")}.");
        }

        /// <summary>
        /// Puts the clip on the clipboard (all its formats, or only its plain text), moves it to the top
        /// of the history, then pastes it into <paramref name="target"/>.
        /// </summary>
        internal async Task PasteAsync(ClipSummary clip, bool plainText, IntPtr target)
        {
            if (_clipboard is null)
            {
                return;
            }

            IReadOnlyList<ClipFormatData> formats;
            try
            {
                formats = Store.GetFormats(clip.Id);
            }
            catch (CryptographicException ex)
            {
                Log.Error($"Couldn't decrypt clip {clip.Id}", ex);
                _tray?.ShowBalloon("Couldn't paste", "This clip is damaged and can't be read.", warning: true);
                return;
            }

            if (formats.Count == 0)
            {
                return;
            }

            bool written;
            if (plainText)
            {
                var text = ClipContent.GetPlainText(formats);
                if (text is null)
                {
                    return;
                }

                _popup?.Hide();
                written = _clipboard.WriteText(text);
            }
            else
            {
                _popup?.Hide();
                written = _clipboard.Write(formats);
            }

            if (!written)
            {
                _tray?.ShowBalloon("Couldn't paste", "Another app is holding the clipboard. Try again.", warning: true);
                return;
            }

            Store.MoveToTop(clip.Id);
            await PasteSender.PasteIntoAsync(target);
        }

        /// <summary>Saves new settings and applies them. Returns an error message, or null when everything worked.</summary>
        internal string? ApplySettings(AppSettings newSettings, bool runAtStartup)
        {
            newSettings.Normalize();
            if (_messages is not null && !_messages.RegisterHotkey(newSettings.Hotkey))
            {
                _messages.RegisterHotkey(Settings.Hotkey);
                return $"{KeyNames.Describe(newSettings.Hotkey)} is already used by another app. Pick a different hotkey.";
            }

            Settings = newSettings;
            SettingsStore.Save(_settingsPath, Settings);
            ApplyRetention();
            _popup?.RefreshIfVisible();

            try
            {
                StartupRegistration.SetEnabled(runAtStartup);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                Log.Error("Couldn't change the startup entry", ex);
                return "Settings were saved, but Windows didn't allow changing 'Run at startup'. Your organisation may block it.";
            }

            return null;
        }

        /// <summary>Turns the global hotkey off while the settings window is recording a new one.</summary>
        internal void SuspendHotkey() => _messages?.UnregisterHotkey();

        internal void ResumeHotkey() => _messages?.RegisterHotkey(Settings.Hotkey);

        private void ShowSettings()
        {
            if (_settingsWindow is not null)
            {
                _settingsWindow.Activate();
                return;
            }

            _settingsWindow = new SettingsWindow(this);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
            _settingsWindow.Activate();
        }

        private void OnClipboardUpdated()
        {
            if (_clipboard is null || ClipboardAccess.CurrentSequence == _clipboard.LastWriteSequence)
            {
                return; // this app's own paste
            }

            // Wait briefly: apps often update the clipboard several times in a row.
            _captureRetries = 0;
            _captureTimer.Stop();
            _captureTimer.Start();
        }

        private void OnCaptureTick(object? sender, EventArgs e)
        {
            _captureTimer.Stop();
            if (_clipboard is null || ClipboardAccess.CurrentSequence == _clipboard.LastWriteSequence)
            {
                return;
            }

            var status = _clipboard.TryRead(out var formats);
            if (status == ReadStatus.Busy)
            {
                if (++_captureRetries <= 5)
                {
                    _captureTimer.Start();
                }
                else
                {
                    Log.Error("Gave up reading the clipboard: another app kept it open.");
                }

                return;
            }

            if (status != ReadStatus.Ok)
            {
                return;
            }

            try
            {
                var thumbnail = ClipContent.GetKind(formats) == ClipKind.Image ? ThumbnailFactory.Create(formats) : null;
                var result = Store.Add(formats, thumbnail);
                Log.Info($"Captured clip {result.Id} ({(result.IsNew ? "new" : "already saved, moved to top")}; {string.Join(", ", formats.Select(f => f.Format))}).");
                if (result.IsNew)
                {
                    ApplyRetention();
                }

                _popup?.RefreshIfVisible();
            }
            catch (SqliteException ex)
            {
                Log.Error("Couldn't save a clip", ex);
            }
        }

        private void ApplyRetention()
        {
            try
            {
                var deleted = Store.ApplyRetention(Settings.MaxEntries, Settings.EffectiveExpireDays);
                if (deleted > 0)
                {
                    Log.Info($"Deleted {deleted} old clip(s).");
                }
            }
            catch (SqliteException ex)
            {
                Log.Error("Couldn't delete old clips", ex);
            }
        }

        private void ExitApp(string reason)
        {
            Log.Info($"Exiting ({reason}).");
            IsExiting = true;
            Cleanup();
            Shutdown();
        }

        private void Cleanup()
        {
            _captureTimer.Stop();
            _retentionTimer.Stop();
            _tray?.Dispose();
            _tray = null;
            _messages?.Dispose();
            _messages = null;
            if (_singleInstance is not null)
            {
                _singleInstance.ReleaseMutex();
                _singleInstance.Dispose();
                _singleInstance = null;
            }
        }

        private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Log.Error("Unexpected error", e.Exception);
            e.Handled = true;
            if (IsExiting)
            {
                // Never block an exit (e.g. a Windows restart) with a dialog. Seen in practice: after a .NET
                // update removed the running runtime's folder, WPF's own shutdown code failed to load
                // System.Diagnostics.Tracing, and the dialog made Windows wait.
                return;
            }

            MessageBox.Show($"Something went wrong:\n\n{e.Exception.Message}\n\nDetails are in {Path.Combine(DataDirectory, "log.txt")}",
                AppName, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
