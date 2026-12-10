namespace FreelanceBilling.Dto;

// Riadok tabuľky time_entry (1.1, 1.3, 1.4); InvoiceItemId = null → nevyfakturovaný.
public record TimeEntryDto(
    int Id,
    int TaskId,
    int? InvoiceItemId,
    DateTime StartedAt,
    DateTime EndedAt,
    string? Description,
    bool Billable);

// Riadok zoznamu 1.2 – s názvom úlohy, projektu a minútami.
public record TimeEntryListRow(
    int Id,
    string TaskTitle,
    string ProjectName,
    DateTime StartedAt,
    DateTime EndedAt,
    int Minutes,
    string? Description,
    bool Billable,
    bool Invoiced);

// Filter pre 1.2; null = nefiltrovať, dátumy vrátane.
public record TimeEntryFilter(
    int? ProjectId = null,
    DateOnly? From = null,
    DateOnly? To = null,
    bool OnlyUninvoiced = false);
