using FreelanceBilling.Dto;
using Npgsql;

namespace FreelanceBilling.Dao;

// Funkcie 3.1 – 3.4 nad invoice_item; meniť sa dajú len ručné položky v drafte.
public class InvoiceItemDao(NpgsqlDataSource db)
{
    // 3.1 Pridanie ručnej položky – null, ak faktúra nie je draft.
    public async Task<int?> InsertAsync(InvoiceItemDto item)
    {
        const string sql = """
            INSERT INTO invoice_item (invoice_id, project_id, description, quantity, unit, unit_price)
            SELECT @invoice_id, NULL, @description, @quantity, @unit, @unit_price
            WHERE EXISTS (SELECT 1 FROM invoice WHERE id = @invoice_id AND status = 'draft')
            RETURNING id
            """;

        await using var cmd = db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("invoice_id", item.InvoiceId);
        cmd.Parameters.AddWithValue("description", item.Description);
        cmd.Parameters.AddWithValue("quantity", item.Quantity);
        cmd.Parameters.AddWithValue("unit", item.Unit);
        cmd.Parameters.AddWithValue("unit_price", item.UnitPrice);

        // WHERE EXISTS neplatí → nič sa nevloží → null.
        var result = await cmd.ExecuteScalarAsync();
        return result is null ? null : (int)result;
    }

    // 3.2 Zoznam položiek faktúry.
    public async Task<List<InvoiceItemListRow>> FindByInvoiceAsync(int invoiceId)
    {
        const string sql = """
            SELECT ii.id, p.name, ii.description, ii.quantity, ii.unit, ii.unit_price,
                   (SELECT COUNT(*) FROM time_entry te WHERE te.invoice_item_id = ii.id)
            FROM invoice_item ii
            LEFT JOIN project p ON p.id = ii.project_id
            WHERE ii.invoice_id = @invoice_id
            ORDER BY ii.id
            """;

        await using var cmd = db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("invoice_id", invoiceId);

        var rows = new List<InvoiceItemListRow>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var quantity = reader.GetDecimal(3);
            var unitPrice = reader.GetDecimal(5);

            rows.Add(new InvoiceItemListRow(
                Id: reader.GetInt32(0),
                ProjectName: reader.IsDBNull(1) ? null : reader.GetString(1),
                Description: reader.GetString(2),
                Quantity: quantity,
                Unit: reader.GetString(4),
                UnitPrice: unitPrice,
                LineTotal: quantity * unitPrice,
                TimeEntryCount: (int)reader.GetInt64(6)));
        }
        return rows;
    }

    // 3.3 Úprava ručnej položky – UPDATE ... FROM kvôli stavu faktúry.
    public async Task<bool> UpdateAsync(InvoiceItemDto item)
    {
        const string sql = """
            UPDATE invoice_item ii
            SET description = @description,
                quantity = @quantity,
                unit = @unit,
                unit_price = @unit_price
            FROM invoice i
            WHERE i.id = ii.invoice_id
              AND ii.id = @id
              AND ii.project_id IS NULL
              AND i.status = 'draft'
            """;

        await using var cmd = db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("id", item.Id);
        cmd.Parameters.AddWithValue("description", item.Description);
        cmd.Parameters.AddWithValue("quantity", item.Quantity);
        cmd.Parameters.AddWithValue("unit", item.Unit);
        cmd.Parameters.AddWithValue("unit_price", item.UnitPrice);

        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    // 3.4 Zmazanie ručnej položky – DELETE ... USING kvôli stavu faktúry.
    public async Task<bool> DeleteAsync(int id)
    {
        const string sql = """
            DELETE FROM invoice_item ii
            USING invoice i
            WHERE i.id = ii.invoice_id
              AND ii.id = @id
              AND ii.project_id IS NULL
              AND i.status = 'draft'
            """;

        await using var cmd = db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("id", id);

        return await cmd.ExecuteNonQueryAsync() == 1;
    }
}
