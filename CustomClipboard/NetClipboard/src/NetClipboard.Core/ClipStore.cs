using Microsoft.Data.Sqlite;

namespace NetClipboard.Core;

/// <summary>
/// Saves clips in a SQLite database: one row per clip in Clips, and its raw format bytes in ClipFormats.
/// History order is the SortOrder column (highest first); a clip moves to the top by getting a new, higher value.
/// </summary>
public sealed class ClipStore
{
    private const int SchemaVersion = 1;

    private readonly string _connectionString;
    private readonly TimeProvider _time;

    public ClipStore(string databasePath, TimeProvider? time = null)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true,
            Pooling = true,
        }.ToString();
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Creates the database and tables if they don't exist yet.</summary>
    public void Initialize()
    {
        using var connection = Open();
        Execute(connection, "PRAGMA auto_vacuum = FULL;"); // only takes effect on a new, empty database
        Execute(connection, "PRAGMA journal_mode = WAL;");
        Execute(connection, """
            CREATE TABLE IF NOT EXISTS Clips(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                SortOrder INTEGER NOT NULL,
                CreatedUtc INTEGER NOT NULL,
                LastUsedUtc INTEGER NOT NULL,
                Kind INTEGER NOT NULL,
                Text TEXT NULL,
                Description TEXT NULL,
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
        Execute(connection, $"PRAGMA user_version = {SchemaVersion};");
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

        var hash = ClipContent.ComputeHash(formats);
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
            VALUES((SELECT COALESCE(MAX(SortOrder), 0) + 1 FROM Clips), $now, $now, $kind, $text, NULL, $width, $height, $hash, $thumbnail)
            """,
            ("$now", now),
            ("$kind", (int)kind),
            ("$text", ClipContent.GetPlainText(formats)),
            ("$width", size?.Width),
            ("$height", size?.Height),
            ("$hash", hash),
            ("$thumbnail", thumbnail));
        var id = (long)Scalar(connection, "SELECT last_insert_rowid()")!;

        foreach (var format in formats)
        {
            Execute(connection, "INSERT INTO ClipFormats(ClipId, Format, Data) VALUES($id, $format, $data)",
                ("$id", id), ("$format", format.Format), ("$data", format.Data));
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
            formats.Add(new ClipFormatData(reader.GetString(0), (byte[])reader.GetValue(1)));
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
            ("$description", string.IsNullOrWhiteSpace(description) ? null : description.Trim()), ("$id", id));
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

    private const string SelectSummary =
        "SELECT Id, Kind, Text, Description, ImageWidth, ImageHeight, Thumbnail, CreatedUtc, LastUsedUtc FROM Clips";

    private static List<ClipSummary> ReadSummaries(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        var clips = new List<ClipSummary>();
        while (reader.Read())
        {
            clips.Add(new ClipSummary
            {
                Id = reader.GetInt64(0),
                Kind = (ClipKind)reader.GetInt32(1),
                Text = reader.IsDBNull(2) ? null : reader.GetString(2),
                Description = reader.IsDBNull(3) ? null : reader.GetString(3),
                ImageWidth = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                ImageHeight = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                Thumbnail = reader.IsDBNull(6) ? null : (byte[])reader.GetValue(6),
                CreatedUtc = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(7)),
                LastUsedUtc = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(8)),
            });
        }

        return clips;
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
