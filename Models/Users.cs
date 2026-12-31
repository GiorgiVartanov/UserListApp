using Npgsql;
using Microsoft.AspNetCore.Identity;

namespace UserListApp.Models;

public record Member(long Id, string Name, string Email, DateTime? LastLogin, bool Blocked, bool Verified)
{
    public string Status => Blocked ? "Blocked" : Verified ? "Active" : "Unverified";
}

public sealed class Users(NpgsqlDataSource db)
{
    private static readonly PasswordHasher<string> Passwords = new();

    public static async Task AddDefaultAccount(NpgsqlConnection connection, string password)
    {
        await using var seed = new NpgsqlCommand("""
            INSERT INTO app_seeds (name) VALUES ('default-user') ON CONFLICT DO NOTHING
            """, connection);

        if (await seed.ExecuteNonQueryAsync() == 0)
            return;

        await using var insert = connection.CreateCommand();
        await Insert(insert, "Admin", "admin@admin.com", password, true);
    }

    public async Task<long?> Register(string name, string email, string password)
    {
        await using var command = db.CreateCommand();

        return await Insert(command, name, email, password, false);
    }

    private static async Task<long?> Insert(NpgsqlCommand command, string name, string email, string password, bool verified)
    {
        command.CommandText = """
            INSERT INTO users (name, email, password_hash, verified) VALUES ($1, $2, $3, $4)
            ON CONFLICT (lower(btrim(email))) DO NOTHING RETURNING id
            """;
        command.Parameters.AddWithValue(name);
        command.Parameters.AddWithValue(email);
        command.Parameters.AddWithValue(Passwords.HashPassword(email, password));
        command.Parameters.AddWithValue(verified);

        return (long?)await command.ExecuteScalarAsync();
    }

    public async Task<(long? Id, bool Blocked)> Login(string email, string password)
    {
        await using var lookup = db.CreateCommand("SELECT id, password_hash FROM users WHERE lower(btrim(email)) = lower($1)");
        lookup.Parameters.AddWithValue(email);
        long id;
        string hash;
        await using (var reader = await lookup.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync())
                return (null, false);
            id = reader.GetInt64(0);
            hash = reader.GetString(1);
        }

        if (Passwords.VerifyHashedPassword(email, hash, password) == PasswordVerificationResult.Failed)
            return (null, false);

        await using var update = db.CreateCommand("UPDATE users SET last_login = now() WHERE id = $1 AND NOT blocked RETURNING id");
        update.Parameters.AddWithValue(id);
        var loggedIn = (long?)await update.ExecuteScalarAsync();

        return (loggedIn, loggedIn == null);
    }

    public async Task<bool> HasAccess(long id)
    {
        await using var command = db.CreateCommand("SELECT EXISTS(SELECT FROM users WHERE id = $1 AND NOT blocked)");
        command.Parameters.AddWithValue(id);

        return (bool)(await command.ExecuteScalarAsync())!;
    }

    public async Task<(string Email, bool Verified)?> ConfirmationRecipient(long id)
    {
        await using var command = db.CreateCommand("SELECT email, verified FROM users WHERE id = $1 AND NOT blocked");
        command.Parameters.AddWithValue(id);
        await using var row = await command.ExecuteReaderAsync();

        if (!await row.ReadAsync())
            return null;

        return (row.GetString(0), row.GetBoolean(1));
    }

    public async Task<bool> Verify(long id)
    {
        await using var command = db.CreateCommand("UPDATE users SET verified = true WHERE id = $1");
        command.Parameters.AddWithValue(id);

        return await command.ExecuteNonQueryAsync() == 1;
    }

    public async Task<List<Member>> List()
    {
        await using var command = db.CreateCommand("""
            SELECT id, name, email, last_login, blocked, verified
            FROM users ORDER BY last_login DESC NULLS LAST, id DESC
            """);
        await using var rows = await command.ExecuteReaderAsync();
        var members = new List<Member>();
        while (await rows.ReadAsync())
            members.Add(new Member(rows.GetInt64(0), rows.GetString(1), rows.GetString(2),
                rows.IsDBNull(3) ? null : rows.GetDateTime(3), rows.GetBoolean(4), rows.GetBoolean(5)));

        return members;
    }

    public async Task<(int Count, bool DeletedCurrent)> DeleteUnverified(long currentId)
    {
        await using var command = db.CreateCommand("""
            WITH deleted AS (
                DELETE FROM users WHERE NOT verified RETURNING id
            )
            SELECT count(*)::int, coalesce(bool_or(id = $1), false) FROM deleted
            """);
        command.Parameters.AddWithValue(currentId);
        await using var result = await command.ExecuteReaderAsync();
        await result.ReadAsync();

        return (result.GetInt32(0), result.GetBoolean(1));
    }

    public async Task<int> Apply(string action, long[] ids)
    {
        var sql = action switch
        {
            "block" => "UPDATE users SET blocked = true WHERE id = ANY($1) AND NOT blocked",
            "unblock" => "UPDATE users SET blocked = false WHERE id = ANY($1) AND blocked",
            "delete" => "DELETE FROM users WHERE id = ANY($1)",
            _ => throw new ArgumentException(nameof(action))
        };
        await using var command = db.CreateCommand(sql);
        command.Parameters.AddWithValue(ids);

        return await command.ExecuteNonQueryAsync();
    }
}
