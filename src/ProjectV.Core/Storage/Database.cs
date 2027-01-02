using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace ProjectV.Core.Storage;

/// <summary>SQLite file with the journal, the undo journal, the grants, the notices, the conversation, the queue, the settings and the routines.</summary>
public sealed class Database
{
    /// <summary>Each entry upgrades the schema by one version. Never edit an entry that was released, add a new one.</summary>
    private static readonly string[] Migrations =
    [
        """
        CREATE TABLE action (
            id          TEXT PRIMARY KEY,
            group_id    TEXT NOT NULL,
            source      TEXT NOT NULL,
            tool        TEXT NOT NULL,
            arguments   TEXT NOT NULL,
            risk        INTEGER NOT NULL,
            state       TEXT NOT NULL,
            decision    TEXT,
            result      TEXT,
            created_at  TEXT NOT NULL,
            finished_at TEXT
        );
        CREATE INDEX action_created ON action (created_at);

        CREATE TABLE undo_entry (
            number    INTEGER PRIMARY KEY AUTOINCREMENT,
            action_id TEXT NOT NULL UNIQUE REFERENCES action (id),
            group_id  TEXT NOT NULL,
            tool      TEXT NOT NULL,
            arguments TEXT NOT NULL,
            state     TEXT NOT NULL
        );

        CREATE TABLE "grant" (
            id         TEXT PRIMARY KEY,
            tool       TEXT NOT NULL,
            scope      TEXT NOT NULL,
            granted_at TEXT NOT NULL,
            revoked_at TEXT
        );
        """,
        """
        CREATE TABLE notice (
            number   INTEGER PRIMARY KEY AUTOINCREMENT,
            id       TEXT NOT NULL UNIQUE,
            module   TEXT NOT NULL,
            title    TEXT NOT NULL,
            text     TEXT NOT NULL,
            actions  TEXT NOT NULL,
            at       TEXT NOT NULL,
            seen_at  TEXT
        );
        """,
        """
        CREATE TABLE message (
            number INTEGER PRIMARY KEY AUTOINCREMENT,
            kind   TEXT NOT NULL,
            text   TEXT NOT NULL,
            at     TEXT NOT NULL,
            turn   TEXT,    -- what the model remembers of this answer and its question, as JSON
            tokens INTEGER, -- how many tokens the model read and wrote
            covers INTEGER, -- last message that a summary replaces
            size   INTEGER NOT NULL
        );
        """,
        "ALTER TABLE message ADD COLUMN group_id TEXT;",
        """
        CREATE TABLE queue (
            number INTEGER PRIMARY KEY AUTOINCREMENT,
            text   TEXT NOT NULL,
            at     TEXT NOT NULL,
            place  INTEGER NOT NULL
        );
        """,
        """
        CREATE TABLE setting (
            name  TEXT PRIMARY KEY,
            value TEXT NOT NULL
        );
        """,
        """
        CREATE TABLE routine (
            id      TEXT PRIMARY KEY,
            name    TEXT NOT NULL,
            phrases TEXT NOT NULL, -- JSON
            steps   TEXT NOT NULL  -- JSON
        );
        """,
        """
        ALTER TABLE routine ADD COLUMN schedule TEXT; -- JSON
        ALTER TABLE routine ADD COLUMN next_at TEXT;
        """,
        "ALTER TABLE notice ADD COLUMN until TEXT;",
    ];

    private readonly string _connectionString;

    public Database(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true }.ToString();
        Migrate();
    }

    public int Execute(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = Open();
        using var command = Command(connection, sql, parameters);
        return command.ExecuteNonQuery();
    }

    public List<T> Query<T>(string sql, Func<SqliteDataReader, T> read, params (string Name, object? Value)[] parameters)
    {
        using var connection = Open();
        using var command = Command(connection, sql, parameters);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
            rows.Add(read(reader));
        return rows;
    }

    public string? Setting(string name) =>
        Query("SELECT value FROM setting WHERE name = $name", row => row.GetString(0), ("$name", name)).SingleOrDefault();

    public void SetSetting(string name, string value) =>
        Execute("INSERT INTO setting (name, value) VALUES ($name, $value) ON CONFLICT (name) DO UPDATE SET value = $value", ("$name", name), ("$value", value));

    /// <summary>Gives the freed place back to the system. Takes a while with a big file.</summary>
    public void Shrink()
    {
        Execute("VACUUM");
        Query("PRAGMA wal_checkpoint(TRUNCATE)", _ => 0);
    }

    /// <summary>The whole database as one file, also when something is being written.</summary>
    public void CopyTo(string file) => Execute("VACUUM INTO $file", ("$file", file));

    /// <summary>Says why a file cannot be the database of this V. Null when it can.</summary>
    public static string? Problem(string file)
    {
        try
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            connection.Open();
            using var check = Command(connection, "PRAGMA quick_check(1)", []);
            if (check.ExecuteScalar() is not "ok")
                return "baza w kopii jest uszkodzona";
            using var version = Command(connection, "PRAGMA user_version", []);
            return Convert.ToInt32(version.ExecuteScalar()) switch
            {
                0 => "to nie jest kopia zapasowa V",
                var number when number > Migrations.Length => "kopia pochodzi z nowszej wersji V, najpierw zaktualizuj V",
                _ => null,
            };
        }
        catch (SqliteException)
        {
            return "baza w kopii jest uszkodzona";
        }
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        connection.CreateFunction<string, string>("fold", Fold, isDeterministic: true);
        return connection;
    }

    /// <summary>For searching: "Żółć" and "zolc" are the same. In SQL it is fold(...).</summary>
    public static string Fold(string text)
    {
        var folded = new StringBuilder(text.Length);
        foreach (var letter in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
                folded.Append(letter == 'ł' ? 'l' : letter);
        }

        return folded.ToString();
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    private void Migrate()
    {
        using var connection = Open();
        using (var wal = Command(connection, "PRAGMA journal_mode = WAL", []))
            wal.ExecuteNonQuery();

        using var version = Command(connection, "PRAGMA user_version", []);
        var current = Convert.ToInt32(version.ExecuteScalar());
        if (current > Migrations.Length)
            throw new InvalidOperationException("Baza pochodzi z nowszej wersji Project V.");

        for (var next = current; next < Migrations.Length; next++)
        {
            using var transaction = connection.BeginTransaction();
            using var command = Command(connection, $"{Migrations[next]} PRAGMA user_version = {next + 1};", []);
            command.Transaction = transaction;
            command.ExecuteNonQuery();
            transaction.Commit();
        }
    }
}
