using Microsoft.EntityFrameworkCore;
using RestAPI.Models.Services;

namespace RestAPI.Models.Data;

public static class Bootstrap
{
    public static Stream Open(string file) =>
        typeof(Bootstrap).Assembly.GetManifestResourceStream("RestAPI.Data." + file)
        ?? throw new FileNotFoundException(file);

    public static async Task Initialize(FirstDbContext db)
    {
        if (await db.Database.CanConnectAsync())
        {
            await db.Database.OpenConnectionAsync();
            using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='employees'";
            if (Convert.ToInt32(await command.ExecuteScalarAsync()) > 0) return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        using var sql = new StreamReader(Open("SQLite.sql"));
        await db.Database.ExecuteSqlRawAsync(await sql.ReadToEndAsync());
        using var json = Open("seed.json");
        var importer = new ImportService(db);
        importer.Read("seed.json", json);
        await importer.Apply();
        await transaction.CommitAsync();
    }
}
