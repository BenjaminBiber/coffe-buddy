using System.Security.Cryptography;
using System.Text;
using CoffeeBuddy.Shared;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace CoffeeBuddy.Server;

/// <summary>Freigeschaltete Premium-Optionen je Nutzer (raumübergreifend) und eingelöste Codes in SQLite.</summary>
public class UnlockStore(SqliteDatabase db, IOptions<CoffeeBuddyOptions> options, TimeProvider time, ILogger<UnlockStore> logger)
{
    public IReadOnlyList<string> Get(string userId)
    {
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT item FROM unlocks WHERE user_id = $u ORDER BY item;";
        cmd.Parameters.AddWithValue("$u", userId);
        using var reader = cmd.ExecuteReader();
        var items = new List<string>();
        while (reader.Read()) items.Add(reader.GetString(0));
        return items;
    }

    /// <summary>Löst den Code für <paramref name="userId"/> ein; jeder Code gilt für genau einen Nutzer.</summary>
    public RedeemResult Redeem(string userId, string code)
    {
        if (UnlockCodes.Verify(options.Value.UnlockSecret, code) is not { } verified)
            return new RedeemResult(RedeemStatus.Invalid, null);
        var (item, normalized) = verified;

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
        using var connection = db.Open();
        using var tx = connection.BeginTransaction();
        using (var check = connection.CreateCommand())
        {
            check.Transaction = tx;
            check.CommandText = "SELECT user_id FROM unlock_codes WHERE code_hash = $h;";
            check.Parameters.AddWithValue("$h", hash);
            if (check.ExecuteScalar() is string owner && !string.Equals(owner, userId, StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning("Freischalt-Code für {Item} von {UserId} schon von {Owner} eingelöst", item, userId, owner);
                return new RedeemResult(RedeemStatus.Used, null);
            }
        }
        Execute(connection, tx, "INSERT OR IGNORE INTO unlock_codes(code_hash, user_id, item, redeemed_at) VALUES ($h, $u, $i, $now);", hash, userId, item);
        Execute(connection, tx, "INSERT OR IGNORE INTO unlocks(user_id, item) VALUES ($u, $i);", hash, userId, item);
        tx.Commit();
        logger.LogInformation("{UserId} hat {Item} freigeschaltet", userId, item);
        return new RedeemResult(RedeemStatus.Ok, item);
    }

    private void Execute(SqliteConnection connection, SqliteTransaction tx, string sql, string hash, string userId, string item)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("$h", hash);
        cmd.Parameters.AddWithValue("$u", userId);
        cmd.Parameters.AddWithValue("$i", item);
        cmd.Parameters.AddWithValue("$now", time.GetUtcNow().ToString("O"));
        cmd.ExecuteNonQuery();
    }
}
