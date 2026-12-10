create table client
(
    id   integer generated always as identity primary key,
    name text not null
);

create table contract
(
    id                 integer generated always as identity primary key,
    client_id          integer        not null references client (id),
    hourly_rate        numeric(10, 2) not null check ( hourly_rate >= 0 ),
    currency           varchar(3)     not null,
    payment_terms_days integer        not null check ( payment_terms_days > 0 )
);

create table project
(
    id                   integer generated always as identity primary key,
    contract_id          integer      not null references contract (id),
    name                 varchar(255) not null,
    hourly_rate_override numeric(10, 2) check ( hourly_rate_override >= 0 )
);

create table task
(
    id         integer generated always as identity primary key,
    project_id integer      not null references project (id),
    title      varchar(255) not null
);

create table invoice
(
    id                integer generated always as identity primary key,
    client_id         integer     not null references client (id),
    invoice_number    varchar(20) not null unique,
    issued_on         date        not null,
    taxable_supply_on date        not null,
    due_on            date        not null,
    currency          varchar(3)  not null,
    status            varchar(20) not null
        check ( status in ('draft', 'issued', 'paid', 'cancelled') ),
    check ( due_on >= issued_on )
);

create table invoice_item
(
    id          integer generated always as identity primary key,
    invoice_id  integer        not null references invoice (id),
    project_id  integer references project (id),
    description text           not null,
    quantity    numeric(10, 2) not null check ( quantity > 0 ),
    unit        varchar(20)    not null,
    unit_price  numeric(10, 2) not null check ( unit_price >= 0 )
);

create table time_entry
(
    id              integer generated always as identity primary key,
    task_id         integer   not null references task (id),
    invoice_item_id integer references invoice_item (id),
    started_at      timestamp not null,
    ended_at        timestamp not null,
    description     text,
    billable        boolean   not null default true,
    check ( ended_at > started_at )
);

create table payment
(
    id         integer generated always as identity primary key,
    invoice_id integer        not null references invoice (id),
    paid_on    date           not null,
    amount     numeric(10, 2) not null check ( amount > 0 )
);