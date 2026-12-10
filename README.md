# FreelanceBilling

Autor: **per0230**


## Požiadavky

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Docker s Docker Compose

### Docker

- **macOS / Windows:** nainštaluj a spusti [Docker Desktop](https://www.docker.com/products/docker-desktop/).
- **Linux** (Ubuntu/Debian):
  ```bash
  sudo apt install docker.io docker-compose-v2
  sudo systemctl start docker
  ```

## Spustenie

V koreni projektu:

```bash
docker compose up -d                       # PostgreSQL 17 na porte 5433
dotnet run --project src/FreelanceBilling  # demo všetkých funkcií
```

Pri prvom štarte sa databáza vytvorí z `db/01_schema.sql` a `db/02_data.sql`.
Program pri každom spustení obnoví testovacie dáta, takže sa dá spúšťať opakovane.

Vypnutie: `docker compose down` (s `-v` zmaže aj dáta).

## Test

Výstup programu je rozdelený na sekcie podľa čísiel funkcií. Očakávané výsledky:

- **1.x** – záznam ID 1 je vyfakturovaný → úprava aj zmazanie vrátia `False`.
- **2.1** – Alfa, november, CZK → faktúra `2026003` za 10 645,50; druhé spustenie → `NothingToInvoice`;
  Beta → 2 200,00; klient 999 → `ClientNotFound`.
- **2.2** – faktúra `2026002` je po splatnosti.
- **Súbežnosť** – bez zámku klienta vzniknú dve faktúry, so zámkom len jedna.

## Iná databáza

Connection string sa dá zmeniť premennou prostredia `DB`
(predvolene `Host=localhost;Port=5433;Database=freelance;Username=app;Password=app`):

```bash
DB="Host=...;Port=...;Database=...;Username=...;Password=..." dotnet run --project src/FreelanceBilling
```

Windows (PowerShell): `$env:DB="Host=..."; dotnet run --project src/FreelanceBilling`
