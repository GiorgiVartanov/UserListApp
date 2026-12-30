using Microsoft.AspNetCore.DataProtection.Repositories;
using Npgsql;
using System.Xml.Linq;

namespace UserListApp.Models;

public static class Database
{
    public static NpgsqlDataSource Connect(IConfiguration config)
    {
        var connection = config.GetConnectionString("Postgres") ?? config["DATABASE_URL"]
            ?? config["POSTGRES_URL"] ?? throw new InvalidOperationException("Set DATABASE_URL or ConnectionStrings__Postgres.");

        if (!connection.StartsWith("postgres://") && !connection.StartsWith("postgresql://"))
            return NpgsqlDataSource.Create(connection);

        var url = new Uri(connection);
        var credentials = url.UserInfo.Split(':', 2);

        return NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder
        {
            Host = url.Host,
            Port = url.Port > 0 ? url.Port : 5432,
            Database = Uri.UnescapeDataString(url.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = credentials.Length > 1 ? Uri.UnescapeDataString(credentials[1]) : null,
            SslMode = url.IsLoopback ? SslMode.Prefer : SslMode.VerifyFull,
            MaxPoolSize = 10
        }.ConnectionString);
    }

    public static async Task Initialize(NpgsqlDataSource db, string? defaultPassword)
    {
        await using var connection = await db.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var mutex = new NpgsqlCommand("SELECT pg_advisory_xact_lock(453585173)", connection);
        await mutex.ExecuteNonQueryAsync();
        using var schema = new StreamReader(typeof(Database).Assembly.GetManifestResourceStream("UserListApp.Models.schema.sql")!);
        await using var command = new NpgsqlCommand(await schema.ReadToEndAsync(), connection);
        await command.ExecuteNonQueryAsync();
        if (!string.IsNullOrEmpty(defaultPassword))
            await Users.AddDefaultAccount(connection, defaultPassword);
        await transaction.CommitAsync();
    }
}

public sealed class DatabaseKeys(NpgsqlDataSource db) : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var command = db.CreateCommand("SELECT xml FROM user_list_keys ORDER BY id");
        using var rows = command.ExecuteReader();
        var keys = new List<XElement>();
        while (rows.Read())
            keys.Add(XElement.Parse(rows.GetString(0)));

        return keys;
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var command = db.CreateCommand("INSERT INTO user_list_keys (xml) VALUES ($1)");
        command.Parameters.AddWithValue(element.ToString());
        command.ExecuteNonQuery();
    }
}
