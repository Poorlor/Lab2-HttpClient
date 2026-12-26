using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using RestAPI.Models.Services;

namespace RestAPI.Models.Data;

public static class Bootstrap
{
    public static Stream Open(string file) =>
        typeof(Bootstrap).Assembly.GetManifestResourceStream("RestAPI.Data." + file)
        ?? throw new FileNotFoundException(file);

    public static async Task Initialize(AppDbContext db)
    {
        var database = db.GetService<IRelationalDatabaseCreator>();
        if (!await database.ExistsAsync())
            await database.CreateAsync();

        if (await database.HasTablesAsync()) return;

        await using var transaction = await db.Database.BeginTransactionAsync();
        using var sql = new StreamReader(Open("PostgreSQL.sql"));
        await db.Database.ExecuteSqlRawAsync(await sql.ReadToEndAsync());
        using var json = Open("seed.json");
        var importer = new ImportService(db);
        importer.Read("seed.json", json);
        await importer.Apply();
        await transaction.CommitAsync();
    }
}
