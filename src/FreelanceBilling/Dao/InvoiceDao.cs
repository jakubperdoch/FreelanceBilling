using System.Data;
using System.Text;
using FreelanceBilling.Dto;
using Npgsql;

namespace FreelanceBilling.Dao;

// Funkcie 2.1 – 2.5 nad invoice; zmeny viacerých tabuliek bežia v transakcii.
public class InvoiceDao(NpgsqlDataSource db)
{
    // ---------------------------------------------------------------- SQL pre 2.1

    // Krok 2: zámok klienta – súbežná fakturácia tu počká.
    private const string SqlLockClient = "SELECT id FROM client WHERE id = @client FOR UPDATE";

    // Len demo súbežnosti: bez zámku.
    private const string SqlFindClient = "SELECT id FROM client WHERE id = @client";

    // Krok 3: nevyfakturované hodiny po projektoch.
    private const string SqlUninvoicedHours = """
        SELECT p.id, p.name, c.payment_terms_days,
               COALESCE(p.hourly_rate_override, c.hourly_rate) AS rate,
               ROUND(SUM(EXTRACT(EPOCH FROM te.ended_at - te.started_at) / 60) / 60, 2) AS hours
        FROM time_entry te
        JOIN task t ON t.id = te.task_id
        JOIN project p ON p.id = t.project_id
        JOIN contract c ON c.id = p.contract_id
        WHERE c.client_id = @client AND c.currency = @currency
          AND te.invoice_item_id IS NULL AND te.billable
          AND te.started_at >= @date_from AND te.started_at < @date_to + 1
        GROUP BY p.id, p.name, rate, c.payment_terms_days
        ORDER BY p.id
        """;

    // Krok 5: zámok číslovania + ďalšie číslo RRRRNNN.
    private const string SqlNumberingLock = "SELECT pg_advisory_xact_lock(1001)";

    private const string SqlNextNumber = """
        SELECT COALESCE(MAX(invoice_number::int), @year * 1000) + 1
        FROM invoice
        WHERE invoice_number LIKE @year || '%'
        """;

    // Krok 6: hlavička faktúry.
    private const string SqlInsertInvoice = """
        INSERT INTO invoice (client_id, invoice_number, issued_on, taxable_supply_on, due_on, currency, status)
        VALUES (@client, @number, @issued_on, @date_to, @due_on, @currency, 'draft')
        RETURNING id
        """;

    // Krok 7: položka za projekt + naviazanie hodín.
    private const string SqlInsertItem = """
        INSERT INTO invoice_item (invoice_id, project_id, description, quantity, unit, unit_price)
        VALUES (@invoice, @project, @description, @hours, 'hod', @rate)
        RETURNING id
        """;

    private const string SqlLinkTimeEntries = """
        UPDATE time_entry te
        SET invoice_item_id = @item
        FROM task t
        WHERE t.id = te.task_id
          AND t.project_id = @project
          AND te.invoice_item_id IS NULL AND te.billable
          AND te.started_at >= @date_from AND te.started_at < @date_to + 1
        """;

    // 2.4 a 2.5: uvoľní hodiny faktúry.
    private const string SqlReleaseTimeEntries = """
        UPDATE time_entry te
        SET invoice_item_id = NULL
        FROM invoice_item ii
        WHERE ii.id = te.invoice_item_id AND ii.invoice_id = @id
        """;

    // Medzivýsledok kroku 3 (jeden projekt).
    private record ProjectHours(int ProjectId, string ProjectName, int PaymentTermsDays, decimal Rate, decimal Hours);

    // ---------------------------------------------------------------- 2.1

    // 2.1 Vystavenie faktúry z hodín; lockClient a delayAfterLoad len pre demo súbežnosti.
    public async Task<CreateInvoiceResult> CreateFromTimeEntriesAsync(
        int clientId, DateOnly dateFrom, DateOnly dateTo, string currency,
        bool lockClient = true, TimeSpan? delayAfterLoad = null)
    {
        // Krok 1: transakcia – všetko cez jedno spojenie; bez CommitAsync nastane rollback.
        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        // Krok 2: zamknúť klienta
        await using (var cmd = new NpgsqlCommand(lockClient ? SqlLockClient : SqlFindClient, conn, tx))
        {
            cmd.Parameters.AddWithValue("client", clientId);
            if (await cmd.ExecuteScalarAsync() is null)
            {
                return CreateInvoiceResult.Failed(CreateInvoiceStatus.ClientNotFound);
            }
        }

        // Krok 3: načítať nevyfakturované hodiny po projektoch
        var projects = new List<ProjectHours>();
        await using (var cmd = new NpgsqlCommand(SqlUninvoicedHours, conn, tx))
        {
            cmd.Parameters.AddWithValue("client", clientId);
            cmd.Parameters.AddWithValue("currency", currency);
            cmd.Parameters.AddWithValue("date_from", dateFrom);
            cmd.Parameters.AddWithValue("date_to", dateTo);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                projects.Add(new ProjectHours(
                    ProjectId: reader.GetInt32(0),
                    ProjectName: reader.GetString(1),
                    PaymentTermsDays: reader.GetInt32(2),
                    Rate: reader.GetDecimal(3),
                    Hours: reader.GetDecimal(4)));
            }
        }

        if (projects.Count == 0)
        {
            return CreateInvoiceResult.Failed(CreateInvoiceStatus.NothingToInvoice);
        }

        if (delayAfterLoad is TimeSpan delay)
        {
            await Task.Delay(delay); // len demo: dá šancu druhej transakcii načítať tie isté hodiny
        }

        // Krok 4: splatnosť = dnes + najkratšia splatnosť zo zmlúv
        var today = DateOnly.FromDateTime(DateTime.Today);
        var dueOn = today.AddDays(projects.Min(p => p.PaymentTermsDays));

        // Krok 5: zámok na číslovanie a ďalšie číslo faktúry
        await using (var cmd = new NpgsqlCommand(SqlNumberingLock, conn, tx))
        {
            await cmd.ExecuteNonQueryAsync();
        }

        string invoiceNumber;
        await using (var cmd = new NpgsqlCommand(SqlNextNumber, conn, tx))
        {
            cmd.Parameters.AddWithValue("year", today.Year);
            var next = (int)(await cmd.ExecuteScalarAsync())!;
            invoiceNumber = next.ToString();
        }

        // Krok 6: hlavička faktúry
        int invoiceId;
        await using (var cmd = new NpgsqlCommand(SqlInsertInvoice, conn, tx))
        {
            cmd.Parameters.AddWithValue("client", clientId);
            cmd.Parameters.AddWithValue("number", invoiceNumber);
            cmd.Parameters.AddWithValue("issued_on", today);
            cmd.Parameters.AddWithValue("date_to", dateTo);
            cmd.Parameters.AddWithValue("due_on", dueOn);
            cmd.Parameters.AddWithValue("currency", currency);
            invoiceId = (int)(await cmd.ExecuteScalarAsync())!;
        }

        // Krok 7: položka za projekt + naviazanie hodín
        foreach (var project in projects)
        {
            int itemId;
            await using (var cmd = new NpgsqlCommand(SqlInsertItem, conn, tx))
            {
                cmd.Parameters.AddWithValue("invoice", invoiceId);
                cmd.Parameters.AddWithValue("project", project.ProjectId);
                cmd.Parameters.AddWithValue("description", project.ProjectName);
                cmd.Parameters.AddWithValue("hours", project.Hours);
                cmd.Parameters.AddWithValue("rate", project.Rate);
                itemId = (int)(await cmd.ExecuteScalarAsync())!;
            }

            await using (var cmd = new NpgsqlCommand(SqlLinkTimeEntries, conn, tx))
            {
                cmd.Parameters.AddWithValue("item", itemId);
                cmd.Parameters.AddWithValue("project", project.ProjectId);
                cmd.Parameters.AddWithValue("date_from", dateFrom);
                cmd.Parameters.AddWithValue("date_to", dateTo);
                await cmd.ExecuteNonQueryAsync();
            }
        }

        // Krok 8: commit
        await tx.CommitAsync();

        var total = projects.Sum(p => p.Hours * p.Rate);
        return CreateInvoiceResult.Created(invoiceId, invoiceNumber, total);
    }

    // ---------------------------------------------------------------- 2.2, 2.3

    // 2.2 Zoznam faktúr podľa filtra.
    public async Task<List<InvoiceListRow>> SearchAsync(InvoiceFilter filter)
    {
        await using var cmd = db.CreateCommand();

        var sql = new StringBuilder("""
            SELECT i.id, i.invoice_number, i.issued_on, i.due_on, i.currency, i.status,
                   cl.name AS client_name,
                   COALESCE(SUM(ii.quantity * ii.unit_price), 0) AS total,
                   (SELECT COALESCE(SUM(pm.amount), 0) FROM payment pm WHERE pm.invoice_id = i.id) AS paid,
                   (i.status = 'issued' AND i.due_on < CURRENT_DATE) AS is_overdue
            FROM invoice i
            JOIN client cl ON cl.id = i.client_id
            LEFT JOIN invoice_item ii ON ii.invoice_id = i.id
            WHERE TRUE
            """);

        if (filter.ClientId is int clientId)
        {
            sql.Append(" AND i.client_id = @client_id");
            cmd.Parameters.AddWithValue("client_id", clientId);
        }
        if (filter.Status is not null)
        {
            sql.Append(" AND i.status = @status");
            cmd.Parameters.AddWithValue("status", filter.Status);
        }
        if (filter.OnlyOverdue)
        {
            sql.Append(" AND i.status = 'issued' AND i.due_on < CURRENT_DATE");
        }
        sql.Append(" GROUP BY i.id, cl.name ORDER BY i.issued_on DESC, i.id DESC");

        cmd.CommandText = sql.ToString();

        var rows = new List<InvoiceListRow>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new InvoiceListRow(
                Id: reader.GetInt32(0),
                InvoiceNumber: reader.GetString(1),
                IssuedOn: reader.GetFieldValue<DateOnly>(2),
                DueOn: reader.GetFieldValue<DateOnly>(3),
                Currency: reader.GetString(4),
                Status: reader.GetString(5),
                ClientName: reader.GetString(6),
                Total: reader.GetDecimal(7),
                Paid: reader.GetDecimal(8),
                IsOverdue: reader.GetBoolean(9)));
        }
        return rows;
    }

    // 2.3 Detail – null, ak neexistuje.
    public async Task<InvoiceDto?> FindByIdAsync(int id)
    {
        const string sql = """
            SELECT id, client_id, invoice_number, issued_on, taxable_supply_on, due_on, currency, status
            FROM invoice
            WHERE id = @id
            """;

        await using var cmd = db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("id", id);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new InvoiceDto(
            Id: reader.GetInt32(0),
            ClientId: reader.GetInt32(1),
            InvoiceNumber: reader.GetString(2),
            IssuedOn: reader.GetFieldValue<DateOnly>(3),
            TaxableSupplyOn: reader.GetFieldValue<DateOnly>(4),
            DueOn: reader.GetFieldValue<DateOnly>(5),
            Currency: reader.GetString(6),
            Status: reader.GetString(7));
    }

    // ---------------------------------------------------------------- 2.4, 2.5

    // 2.4 Zmena stavu: draft → issued → paid; draft/issued → cancelled uvoľní hodiny.
    public async Task<bool> ChangeStatusAsync(int id, string newStatus)
    {
        // Povolené pôvodné stavy.
        string[] allowedFrom = newStatus switch
        {
            InvoiceStatus.Issued => [InvoiceStatus.Draft],
            InvoiceStatus.Paid => [InvoiceStatus.Issued],
            InvoiceStatus.Cancelled => [InvoiceStatus.Draft, InvoiceStatus.Issued],
            _ => []
        };
        if (allowedFrom.Length == 0)
        {
            return false;
        }

        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        // Kontrola stavu vo WHERE – atomicky so zmenou.
        await using (var cmd = new NpgsqlCommand(
            "UPDATE invoice SET status = @new_status WHERE id = @id AND status = ANY(@from)", conn, tx))
        {
            cmd.Parameters.AddWithValue("id", id);
            cmd.Parameters.AddWithValue("new_status", newStatus);
            cmd.Parameters.AddWithValue("from", allowedFrom);
            if (await cmd.ExecuteNonQueryAsync() == 0)
            {
                return false;
            }
        }

        if (newStatus == InvoiceStatus.Cancelled)
        {
            await using var cmd = new NpgsqlCommand(SqlReleaseTimeEntries, conn, tx);
            cmd.Parameters.AddWithValue("id", id);
            await cmd.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
        return true;
    }

    // 2.5 Zmazanie – len draft; uvoľní hodiny, zmaže položky aj faktúru.
    public async Task<bool> DeleteAsync(int id)
    {
        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        // Zámok faktúry počas mazania.
        await using (var cmd = new NpgsqlCommand("SELECT status FROM invoice WHERE id = @id FOR UPDATE", conn, tx))
        {
            cmd.Parameters.AddWithValue("id", id);
            var status = (string?)await cmd.ExecuteScalarAsync();
            if (status != InvoiceStatus.Draft)
            {
                return false;
            }
        }

        // Poradie podľa cudzích kľúčov.
        string[] commands =
        [
            SqlReleaseTimeEntries,
            "DELETE FROM invoice_item WHERE invoice_id = @id",
            "DELETE FROM invoice WHERE id = @id"
        ];
        foreach (var sql in commands)
        {
            await using var cmd = new NpgsqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("id", id);
            await cmd.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
        return true;
    }
}
