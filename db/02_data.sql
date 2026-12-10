insert into client (name)
values ('Alfa s.r.o.'),
       ('Beta a.s.');

insert into contract (client_id, hourly_rate, currency, payment_terms_days)
values (1, 650.00, 'CZK', 14),
       (1, 700.00, 'CZK', 21),
       (2, 800.00, 'CZK', 30),
       (2,  45.00, 'EUR', 14);

insert into project (contract_id, name, hourly_rate_override)
values (1, 'E-shop Next.js', null),
       (2, 'Migrácia CMS',   750.00),
       (3, 'Firemný web',    null),
       (4, 'API integrácia', null);

insert into task (project_id, title)
values (1, 'Košík a objednávka'),
       (1, 'Platobná brána'),
       (2, 'Export dát zo starého CMS'),
       (2, 'Import do nového CMS'),
       (3, 'Úvodná stránka'),
       (4, 'REST endpointy');

insert into invoice (client_id, invoice_number, issued_on, taxable_supply_on, due_on, currency, status)
values (1, '2026001', '2026-10-05', '2026-09-30', '2026-10-19', 'CZK', 'paid'),
       (2, '2026002', '2026-10-10', '2026-09-30', '2026-11-09', 'CZK', 'issued');

insert into invoice_item (invoice_id, project_id, description, quantity, unit, unit_price)
values (1, 1,    'E-shop Next.js',   4.00, 'hod', 650.00),
       (2, 3,    'Firemný web',      3.00, 'hod', 800.00),
       (2, null, 'Doména a hosting', 1.00, 'ks',  500.00);

insert into payment (invoice_id, paid_on, amount)
values (1, '2026-10-15', 2600.00),
       (2, '2026-11-20', 1000.00);

insert into time_entry (task_id, invoice_item_id, started_at, ended_at, description, billable)
values
    -- vyfakturované
    (1, 1,    '2026-09-15 09:00', '2026-09-15 13:00', 'Návrh košíka',              true),
    (5, 2,    '2026-09-20 10:00', '2026-09-20 13:00', 'Wireframy úvodnej stránky', true),
    -- Alfa / E-shop
    (1, null, '2026-11-03 09:00', '2026-11-03 12:30', 'Košík – backend',           true),
    (2, null, '2026-11-10 13:00', '2026-11-10 15:15', 'Napojenie platobnej brány', true),
    (2, null, '2026-11-30 16:00', '2026-11-30 18:10', 'Testy platieb',             true),
    (1, null, '2026-11-12 10:00', '2026-11-12 11:00', 'Interná porada',            false),
    (1, null, '2026-12-02 09:00', '2026-12-02 11:00', 'Úpravy po review',          true),
    -- Alfa / Migrácia CMS
    (3, null, '2026-11-05 09:00', '2026-11-05 13:00', 'Export článkov',            true),
    (4, null, '2026-11-18 14:00', '2026-11-18 17:20', 'Import a kontrola',         true),
    -- Beta / Firemný web
    (5, null, '2026-11-07 10:00', '2026-11-07 12:45', 'Responzívne menu',          true),
    (5, null, '2026-12-04 10:00', '2026-12-04 11:30', null,                        true),
    -- Beta / API (EUR)
    (6, null, '2026-11-14 09:00', '2026-11-14 12:00', 'Endpoint pre objednávky',   true),
    (6, null, '2026-11-21 13:00', '2026-11-21 15:30', 'Autentifikácia',            true);
