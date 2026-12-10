namespace FreelanceBilling.Dto;

// Riadok tabuľky invoice_item (3.1, 3.3); ProjectId = null → ručná položka.
public record InvoiceItemDto(
    int Id,
    int InvoiceId,
    int? ProjectId,
    string Description,
    decimal Quantity,
    string Unit,
    decimal UnitPrice);

// Riadok zoznamu 3.2 – s projektom, sumou riadku a počtom naviazaných hodín.
public record InvoiceItemListRow(
    int Id,
    string? ProjectName,
    string Description,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    decimal LineTotal,
    int TimeEntryCount);
