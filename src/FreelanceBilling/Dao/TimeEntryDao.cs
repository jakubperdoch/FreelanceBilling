using System.Text;
using FreelanceBilling.Dto;
using Npgsql;

namespace FreelanceBilling.Dao;

// Funkcie 1.1 – 1.5 nad time_entry; meniť a mazať sa dá len nevyfakturovaný záznam.
public class TimeEntryDao(NpgsqlDataSource db)
{
    // 1.1 Vytvorenie – nový záznam je vždy nevyfakturovaný.
    public async Task<int> InsertAsync(TimeEntryDto entry)
    {
        const string sql = """
            INSERT INTO time_entry (task_id, started_at, ended_at, description, billable)
            VALUES (@task_id, @started_at, @ended_at, @description, @billable)
            RETURNING id
            """;

        await using var cmd = db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("task_id", entry.TaskId);
        cmd.Parameters.AddWithValue("started_at", entry.StartedAt);
        cmd.Parameters.AddWithValue("ended_at", entry.EndedAt);
        cmd.Parameters.AddWithValue("description", (object?)entry.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("billable", entry.Billable);

        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    // 1.2 Zoznam podľa filtra.
    public async Task<List<TimeEntryListRow>> SearchAsync(TimeEntryFilter filter)
    {
        await using var cmd = db.CreateCommand();

        var sql = new StringBuilder("""
            SELECT te.id, t.title, p.name, te.started_at, te.ended_at,
                   te.description, te.billable, te.invoice_item_id
            FROM time_entry te
            JOIN task t ON t.id = te.task_id
            JOIN project p ON p.id = t.project_id
            WHERE TRUE
            """);

        // Podmienka len pre vyplnené časti filtra, hodnoty vždy ako parametre.
        if (filter.ProjectId is int projectId)
        {
            sql.Append(" AND p.id = @project_id");
            cmd.Parameters.AddWithValue("project_id", projectId);
        }
        if (filter.From is DateOnly from)
        {
            sql.Append(" AND te.started_at >= @from");
            cmd.Parameters.AddWithValue("from", from);
        }
        if (filter.To is DateOnly to)
        {
            sql.Append(" AND te.started_at < @to + 1");
            cmd.Parameters.AddWithValue("to", to);
        }
        if (filter.OnlyUninvoiced)
        {
            sql.Append(" AND te.invoice_item_id IS NULL");
        }
        sql.Append(" ORDER BY te.started_at, te.id");

        cmd.CommandText = sql.ToString();

        var rows = new List<TimeEntryListRow>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var startedAt = reader.GetDateTime(3);
            var endedAt = reader.GetDateTime(4);

            rows.Add(new TimeEntryListRow(
                Id: reader.GetInt32(0),
                TaskTitle: reader.GetString(1),
                ProjectName: reader.GetString(2),
                StartedAt: startedAt,
                EndedAt: endedAt,
                Minutes: (int)(endedAt - startedAt).TotalMinutes,
                Description: reader.IsDBNull(5) ? null : reader.GetString(5),
                Billable: reader.GetBoolean(6),
                Invoiced: !reader.IsDBNull(7)));
        }
        return rows;
    }

    // 1.3 Detail – null, ak neexistuje.
    public async Task<TimeEntryDto?> FindByIdAsync(int id)
    {
        const string sql = """
            SELECT id, task_id, invoice_item_id, started_at, ended_at, description, billable
            FROM time_entry
            WHERE id = @id
            """;

        await using var cmd = db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("id", id);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new TimeEntryDto(
            Id: reader.GetInt32(0),
            TaskId: reader.GetInt32(1),
            InvoiceItemId: reader.IsDBNull(2) ? null : reader.GetInt32(2),
            StartedAt: reader.GetDateTime(3),
            EndedAt: reader.GetDateTime(4),
            Description: reader.IsDBNull(5) ? null : reader.GetString(5),
            Billable: reader.GetBoolean(6));
    }

    // 1.4 Úprava – kontrola „nevyfakturovaný“ je vo WHERE, teda atomicky so zmenou.
    public async Task<bool> UpdateAsync(TimeEntryDto entry)
    {
        const string sql = """
            UPDATE time_entry
            SET task_id = @task_id,
                started_at = @started_at,
                ended_at = @ended_at,
                description = @description,
                billable = @billable
            WHERE id = @id AND invoice_item_id IS NULL
            """;

        await using var cmd = db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("id", entry.Id);
        cmd.Parameters.AddWithValue("task_id", entry.TaskId);
        cmd.Parameters.AddWithValue("started_at", entry.StartedAt);
        cmd.Parameters.AddWithValue("ended_at", entry.EndedAt);
        cmd.Parameters.AddWithValue("description", (object?)entry.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("billable", entry.Billable);

        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    // 1.5 Zmazanie – len nevyfakturovaný záznam.
    public async Task<bool> DeleteAsync(int id)
    {
        const string sql = "DELETE FROM time_entry WHERE id = @id AND invoice_item_id IS NULL";

        await using var cmd = db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("id", id);

        return await cmd.ExecuteNonQueryAsync() == 1;
    }
}
