using Npgsql;

namespace FreelanceBilling;

internal static class Db
{
    private const string DefaultConnectionString =
        "Host=localhost;Port=5433;Database=freelance;Username=app;Password=app";

    // Pool spojení – vytvára sa raz za beh programu.
    public static NpgsqlDataSource Create()
    {
        var connectionString = Environment.GetEnvironmentVariable("DB") ?? DefaultConnectionString;
        return NpgsqlDataSource.Create(connectionString);
    }

    // Zmaže všetky tabuľky a znova spustí db/01_schema.sql a db/02_data.sql,
    // aby sa demo dalo spúšťať opakovane s rovnakými dátami.
    public static async Task ResetAsync(NpgsqlDataSource dataSource)
    {
        var dbFolder = FindDbFolder();
        var schema = await File.ReadAllTextAsync(Path.Combine(dbFolder, "01_schema.sql"));
        var data = await File.ReadAllTextAsync(Path.Combine(dbFolder, "02_data.sql"));

        var sql = "DROP SCHEMA public CASCADE; CREATE SCHEMA public;\n" + schema + "\n" + data;

        await using var cmd = dataSource.CreateCommand(sql);
        await cmd.ExecuteNonQueryAsync();
    }

    // Program beží z bin/Debug/net10.0 – ideme hore po priečinkoch, kým nenájdeme db/.
    private static string FindDbFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "db");
            if (File.Exists(Path.Combine(candidate, "01_schema.sql")))
            {
                return candidate;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Priečinok db/ so SQL skriptami sa nenašiel.");
    }
}
