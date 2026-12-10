using System.Text;
using FreelanceBilling;
using FreelanceBilling.Dao;
using FreelanceBilling.Dto;

// Príprava: UTF-8 výpis, pool spojení, čistá DB a DAO objekty
Console.OutputEncoding = Encoding.UTF8;

await using var db = Db.Create();
await Db.ResetAsync(db);
Console.WriteLine("DB obnovená.");

var timeEntries = new TimeEntryDao(db);
var invoices = new InvoiceDao(db);
var invoiceItems = new InvoiceItemDao(db);

var november1 = new DateOnly(2026, 11, 1);
var november30 = new DateOnly(2026, 11, 30);

// 1.1 Vytvorenie nového záznamu
Heading("1.1 Vytvorenie záznamu");
var newEntryId = await timeEntries.InsertAsync(new TimeEntryDto(
    Id: 0, TaskId: 1, InvoiceItemId: null,
    StartedAt: new DateTime(2026, 11, 25, 9, 0, 0),
    EndedAt: new DateTime(2026, 11, 25, 10, 30, 0),
    Description: "Oprava chyby v košíku",
    Billable: true));
Console.WriteLine($"Nové ID: {newEntryId}");

// 1.3 Detail existujúceho a neexistujúceho záznamu
Heading("1.3 Detail záznamu");
var newEntry = await timeEntries.FindByIdAsync(newEntryId);
PrintTimeEntry(newEntry);
Console.Write("ID 999: ");
PrintTimeEntry(await timeEntries.FindByIdAsync(999));

// 1.4 Úprava nového (prejde) a vyfakturovaného záznamu (neprejde)
Heading("1.4 Úprava záznamu");
var changed = newEntry! with { EndedAt = new DateTime(2026, 11, 25, 11, 0, 0), Description = "Oprava košíka + test" };
Console.WriteLine($"ID {newEntryId}: {await timeEntries.UpdateAsync(changed)}");
PrintTimeEntry(await timeEntries.FindByIdAsync(newEntryId));
var invoicedEntry = (await timeEntries.FindByIdAsync(1))!;
Console.WriteLine($"ID 1 (vyfakturovaný): {await timeEntries.UpdateAsync(invoicedEntry with { Description = "zmena" })}");

// 1.2 Zoznam bez filtra a s filtrom
Heading("1.2 Zoznam záznamov");
Console.WriteLine("Všetky:");
PrintTimeEntryList(await timeEntries.SearchAsync(new TimeEntryFilter()));
Console.WriteLine("E-shop, november, nevyfakturované:");
PrintTimeEntryList(await timeEntries.SearchAsync(new TimeEntryFilter(ProjectId: 1, From: november1, To: november30, OnlyUninvoiced: true)));

// 1.5 Zmazanie nového (prejde) a vyfakturovaného záznamu (neprejde)
Heading("1.5 Zmazanie záznamu");
Console.WriteLine($"ID {newEntryId}: {await timeEntries.DeleteAsync(newEntryId)}");
Console.WriteLine($"ID 1 (vyfakturovaný): {await timeEntries.DeleteAsync(1)}");

// 2.1 Fakturácia: Alfa, Alfa znova, Beta, neexistujúci klient
Heading("2.1 Vystavenie faktúry");
Console.Write("Alfa:       ");
var alfaInvoice = await invoices.CreateFromTimeEntriesAsync(1, november1, november30, "CZK");
PrintCreateResult(alfaInvoice);
Console.Write("Alfa znova: ");
PrintCreateResult(await invoices.CreateFromTimeEntriesAsync(1, november1, november30, "CZK"));
Console.Write("Beta:       ");
var betaInvoice = await invoices.CreateFromTimeEntriesAsync(2, november1, november30, "CZK");
PrintCreateResult(betaInvoice);
Console.Write("Klient 999: ");
PrintCreateResult(await invoices.CreateFromTimeEntriesAsync(999, november1, november30, "CZK"));

var alfaInvoiceId = alfaInvoice.InvoiceId!.Value;
var betaInvoiceId = betaInvoice.InvoiceId!.Value;

// 3.2 Položky novej faktúry Alfa
Heading("3.2 Položky faktúry");
PrintItems(await invoiceItems.FindByInvoiceAsync(alfaInvoiceId));

// 3.1 Ručná položka do draftu (prejde) a do vystavenej faktúry (neprejde)
Heading("3.1 Pridanie ručnej položky");
var manualItemId = await invoiceItems.InsertAsync(new InvoiceItemDto(
    Id: 0, InvoiceId: alfaInvoiceId, ProjectId: null,
    Description: "Cestovné", Quantity: 1, Unit: "ks", UnitPrice: 450));
Console.WriteLine($"Draft {alfaInvoice.InvoiceNumber}: {manualItemId?.ToString() ?? "nevložené"}");
var rejectedItemId = await invoiceItems.InsertAsync(new InvoiceItemDto(
    Id: 0, InvoiceId: 2, ProjectId: null,
    Description: "Cestovné", Quantity: 1, Unit: "ks", UnitPrice: 450));
Console.WriteLine($"Vystavená 2026002: {rejectedItemId?.ToString() ?? "nevložené"}");

// 3.3 Úprava ručnej položky (prejde) a položky z hodín (neprejde)
Heading("3.3 Úprava ručnej položky");
var manualItem = new InvoiceItemDto(manualItemId!.Value, alfaInvoiceId, null, "Cestovné Ostrava – Praha", 2, "ks", 450);
Console.WriteLine($"Ručná {manualItemId}: {await invoiceItems.UpdateAsync(manualItem)}");
var projectItem = (await invoiceItems.FindByInvoiceAsync(alfaInvoiceId))[0];
var projectItemChange = new InvoiceItemDto(projectItem.Id, alfaInvoiceId, null, "pokus", 10, "hod", 650);
Console.WriteLine($"Z hodín {projectItem.Id}: {await invoiceItems.UpdateAsync(projectItemChange)}");
PrintItems(await invoiceItems.FindByInvoiceAsync(alfaInvoiceId));

// 3.4 Zmazanie ručnej položky z draftu (prejde) a z vystavenej faktúry (neprejde)
Heading("3.4 Zmazanie ručnej položky");
Console.WriteLine($"Ručná {manualItemId} (draft): {await invoiceItems.DeleteAsync(manualItemId.Value)}");
Console.WriteLine($"Ručná 3 (vystavená): {await invoiceItems.DeleteAsync(3)}");

// 2.2 Zoznam faktúr bez filtra, podľa klienta a po splatnosti
Heading("2.2 Zoznam faktúr");
Console.WriteLine("Všetky:");
PrintInvoiceList(await invoices.SearchAsync(new InvoiceFilter()));
Console.WriteLine("Alfa:");
PrintInvoiceList(await invoices.SearchAsync(new InvoiceFilter(ClientId: 1)));
Console.WriteLine("Po splatnosti:");
PrintInvoiceList(await invoices.SearchAsync(new InvoiceFilter(OnlyOverdue: true)));

// 2.3 Detail existujúcej a neexistujúcej faktúry
Heading("2.3 Detail faktúry");
PrintInvoice(await invoices.FindByIdAsync(alfaInvoiceId));
Console.Write("ID 999: ");
PrintInvoice(await invoices.FindByIdAsync(999));

// 2.4 Povolené a zakázané prechody stavov; zrušenie uvoľní hodiny
Heading("2.4 Zmena stavu");
Console.WriteLine($"{alfaInvoice.InvoiceNumber} → issued:    {await invoices.ChangeStatusAsync(alfaInvoiceId, InvoiceStatus.Issued)}");
Console.WriteLine($"{alfaInvoice.InvoiceNumber} → paid:      {await invoices.ChangeStatusAsync(alfaInvoiceId, InvoiceStatus.Paid)}");
Console.WriteLine($"{alfaInvoice.InvoiceNumber} → cancelled: {await invoices.ChangeStatusAsync(alfaInvoiceId, InvoiceStatus.Cancelled)}");
Console.WriteLine($"{betaInvoice.InvoiceNumber} → cancelled: {await invoices.ChangeStatusAsync(betaInvoiceId, InvoiceStatus.Cancelled)}");
Console.WriteLine("Uvoľnené hodiny Beta:");
PrintTimeEntryList(await timeEntries.SearchAsync(new TimeEntryFilter(ProjectId: 3, From: november1, To: november30, OnlyUninvoiced: true)));

// 2.5 Zmazanie draftu (prejde) a zaplatenej faktúry (neprejde)
Heading("2.5 Zmazanie faktúry");
Console.Write("Nová Beta: ");
var betaAgain = await invoices.CreateFromTimeEntriesAsync(2, november1, november30, "CZK");
PrintCreateResult(betaAgain);
Console.WriteLine($"{betaAgain.InvoiceNumber} (draft): {await invoices.DeleteAsync(betaAgain.InvoiceId!.Value)}");
Console.WriteLine($"2026001 (paid): {await invoices.DeleteAsync(1)}");
Console.WriteLine("Uvoľnené hodiny Beta:");
PrintTimeEntryList(await timeEntries.SearchAsync(new TimeEntryFilter(ProjectId: 3, From: november1, To: november30, OnlyUninvoiced: true)));

// Súbežnosť 2.1: bez zámku klienta vzniknú dve faktúry, so zámkom jedna
Heading("Súbežnosť 2.1 – bez zámku");
await RunConcurrentInvoicing(lockClient: false);

Heading("Súbežnosť 2.1 – so zámkom");
await RunConcurrentInvoicing(lockClient: true);

// Pomocné funkcie

// Dve fakturácie Alfy naraz; oneskorenie zaručí, že obe načítajú tie isté hodiny
async Task RunConcurrentInvoicing(bool lockClient)
{
    await Db.ResetAsync(db);

    var delay = TimeSpan.FromSeconds(1);
    var first = invoices.CreateFromTimeEntriesAsync(1, november1, november30, "CZK", lockClient, delay);
    var second = invoices.CreateFromTimeEntriesAsync(1, november1, november30, "CZK", lockClient, delay);
    var results = await Task.WhenAll(first, second);

    foreach (var result in results)
    {
        PrintCreateResult(result);
    }
    PrintInvoiceList(await invoices.SearchAsync(new InvoiceFilter(ClientId: 1, Status: InvoiceStatus.Draft)));
}


// Helper functions

static void Heading(string title)
{
    Console.WriteLine();
    Console.WriteLine($"=== {title} ===");
}

static void PrintTimeEntry(TimeEntryDto? e)
{
    if (e is null)
    {
        Console.WriteLine("nenájdený");
        return;
    }
    var invoiced = e.InvoiceItemId is null ? "nevyfakt." : $"položka {e.InvoiceItemId}";
    Console.WriteLine($"#{e.Id} úloha {e.TaskId}, {e.StartedAt:d.M.yyyy HH:mm}–{e.EndedAt:HH:mm}, " +
                      $"{e.Description ?? "-"}, {invoiced}");
}

static void PrintTimeEntryList(List<TimeEntryListRow> rows)
{
    foreach (var r in rows)
    {
        var flags = (r.Billable ? "" : " [nefakt.]") + (r.Invoiced ? " [vyfakt.]" : "");
        Console.WriteLine($"  #{r.Id,-3} {r.StartedAt:d.M. HH:mm} {r.Minutes,4} min  " +
                          $"{r.ProjectName} – {r.Description ?? "-"}{flags}");
    }
    Console.WriteLine($"  ({rows.Count})");
}

static void PrintCreateResult(CreateInvoiceResult r)
{
    if (r.Status == CreateInvoiceStatus.Created)
    {
        Console.WriteLine($"{r.InvoiceNumber}, spolu {r.Total:N2}");
    }
    else
    {
        Console.WriteLine(r.Status);
    }
}

static void PrintItems(List<InvoiceItemListRow> items)
{
    foreach (var i in items)
    {
        var source = i.ProjectName is null ? "ručná" : "z hodín";
        Console.WriteLine($"  #{i.Id,-3} {i.Description} ({source}): {i.Quantity:N2} {i.Unit} × {i.UnitPrice:N2} " +
                          $"= {i.LineTotal:N2}, záznamov: {i.TimeEntryCount}");
    }
}

static void PrintInvoiceList(List<InvoiceListRow> rows)
{
    foreach (var r in rows)
    {
        var overdue = r.IsOverdue ? " PO SPLATNOSTI" : "";
        Console.WriteLine($"  {r.InvoiceNumber} {r.ClientName,-12} {r.Status,-9} splatná {r.DueOn:d.M.yyyy}, " +
                          $"suma {r.Total:N2} {r.Currency}, zaplatené {r.Paid:N2}{overdue}");
    }
    Console.WriteLine($"  ({rows.Count})");
}

static void PrintInvoice(InvoiceDto? i)
{
    if (i is null)
    {
        Console.WriteLine("nenájdená");
        return;
    }
    Console.WriteLine($"{i.InvoiceNumber}, klient {i.ClientId}, {i.Status}, {i.Currency}, " +
                      $"vystavená {i.IssuedOn:d.M.yyyy}, DUZP {i.TaxableSupplyOn:d.M.yyyy}, splatná {i.DueOn:d.M.yyyy}");
}
