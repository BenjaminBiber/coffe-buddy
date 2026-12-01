using Microsoft.Data.Sqlite;

namespace CoffeeBuddy.Server;

/// <summary>SQLite-Datei aus <c>ConnectionStrings:Db</c>; legt beim Erzeugen das Schema an bzw. hebt es an.</summary>
public class SqliteDatabase
{
    public const string DefaultConnectionString = "Data Source=coffeebuddy.db";

    /// <summary>Schema-Versionen in Reihenfolge; Index + 1 = Versionsnummer. Nur anhängen, nie ändern.</summary>
    private static readonly string[] Migrations =
    [
        """
        CREATE TABLE profiles(
            user_id TEXT PRIMARY KEY COLLATE NOCASE,
            display_name TEXT NOT NULL,
            avatar_json TEXT NULL,
            updated_at TEXT NOT NULL);
        CREATE TABLE mutes(
            user_id TEXT NOT NULL COLLATE NOCASE,
            muted_id TEXT NOT NULL COLLATE NOCASE,
            PRIMARY KEY(user_id, muted_id));
        """,
        // Räume: Profile und Stummschaltungen gehören ab jetzt zu einem Raum; Bestehendes wandert in den
        // Raum des alten Team-Schlüssels (RoomStore.LegacyRoomId).
        """
        CREATE TABLE rooms(
            id TEXT PRIMARY KEY,
            name TEXT NOT NULL,
            code_hash TEXT NOT NULL UNIQUE,
            created_at TEXT NOT NULL);
        CREATE TABLE profiles_v2(
            room_id TEXT NOT NULL,
            user_id TEXT NOT NULL COLLATE NOCASE,
            display_name TEXT NOT NULL,
            avatar_json TEXT NULL,
            updated_at TEXT NOT NULL,
            PRIMARY KEY(room_id, user_id));
        INSERT INTO profiles_v2 SELECT 'team', user_id, display_name, avatar_json, updated_at FROM profiles;
        DROP TABLE profiles;
        ALTER TABLE profiles_v2 RENAME TO profiles;
        CREATE TABLE mutes_v2(
            room_id TEXT NOT NULL,
            user_id TEXT NOT NULL COLLATE NOCASE,
            muted_id TEXT NOT NULL COLLATE NOCASE,
            PRIMARY KEY(room_id, user_id, muted_id));
        INSERT INTO mutes_v2 SELECT 'team', user_id, muted_id FROM mutes;
        DROP TABLE mutes;
        ALTER TABLE mutes_v2 RENAME TO mutes;
        """,
        // Premium-Optionen: Freischaltungen gelten je Nutzer in allen Räumen; eingelöste Codes nur als Hash.
        """
        CREATE TABLE unlocks(
            user_id TEXT NOT NULL COLLATE NOCASE,
            item TEXT NOT NULL,
            PRIMARY KEY(user_id, item));
        CREATE TABLE unlock_codes(
            code_hash TEXT PRIMARY KEY,
            user_id TEXT NOT NULL COLLATE NOCASE,
            item TEXT NOT NULL,
            redeemed_at TEXT NOT NULL);
        """,
    ];

    private readonly string _connectionString;

    public SqliteDatabase(string connectionString)
    {
        _connectionString = connectionString;
        Migrate();
    }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    public int Version
    {
        get
        {
            using var connection = Open();
            return CurrentVersion(connection);
        }
    }

    private void Migrate()
    {
        using var connection = Open();
        Execute(connection, "PRAGMA journal_mode=WAL;");
        Execute(connection, "CREATE TABLE IF NOT EXISTS schema_version(version INTEGER NOT NULL);");

        for (var version = CurrentVersion(connection); version < Migrations.Length; version++)
        {
            using var tx = connection.BeginTransaction();
            Execute(connection, Migrations[version], tx);
            Execute(connection, "DELETE FROM schema_version;", tx);
            Execute(connection, $"INSERT INTO schema_version(version) VALUES ({version + 1});", tx);
            tx.Commit();
        }
    }

    private static int CurrentVersion(SqliteConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT MAX(version) FROM schema_version;";
        return cmd.ExecuteScalar() is long v ? (int)v : 0;
    }

    private static void Execute(SqliteConnection connection, string sql, SqliteTransaction? tx = null)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
