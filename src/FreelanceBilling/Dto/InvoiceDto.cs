namespace FreelanceBilling.Dto;

// Povolené stavy faktúry (zhodné s CHECK v schéme).
public static class InvoiceStatus
{
    public const string Draft = "draft";
    public const string Issued = "issued";
    public const string Paid = "paid";
    public const string Cancelled = "cancelled";
}

// Riadok tabuľky invoice (2.3).
public record InvoiceDto(
    int Id,
    int ClientId,
    string InvoiceNumber,
    DateOnly IssuedOn,
    DateOnly TaxableSupplyOn,
    DateOnly DueOn,
    string Currency,
    string Status);

// Riadok zoznamu 2.2 – s klientom, sumou, zaplatenou čiastkou a príznakom po splatnosti.
public record InvoiceListRow(
    int Id,
    string InvoiceNumber,
    DateOnly IssuedOn,
    DateOnly DueOn,
    string Currency,
    string Status,
    string ClientName,
    decimal Total,
    decimal Paid,
    bool IsOverdue);

// Filter pre 2.2; null = nefiltrovať.
public record InvoiceFilter(
    int? ClientId = null,
    string? Status = null,
    bool OnlyOverdue = false);

// Ako dopadla funkcia 2.1.
public enum CreateInvoiceStatus
{
    Created,
    ClientNotFound,
    NothingToInvoice
}

// Výsledok 2.1; id, číslo a suma len pri Created.
public record CreateInvoiceResult(
    CreateInvoiceStatus Status,
    int? InvoiceId,
    string? InvoiceNumber,
    decimal Total)
{
    public static CreateInvoiceResult Created(int invoiceId, string invoiceNumber, decimal total) =>
        new(CreateInvoiceStatus.Created, invoiceId, invoiceNumber, total);

    public static CreateInvoiceResult Failed(CreateInvoiceStatus status) =>
        new(status, null, null, 0);
}
