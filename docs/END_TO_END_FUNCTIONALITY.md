# ProofPurge — Complete End-to-End Functionality Guide

> **Autonomous, Zero-Downtime Database Archiving, Foreign-Key Cascade Purging, Idempotent SQL Server & PostgreSQL Restore, Azure Blob Lifecycle, and Cryptographic Compliance Engine (CLI + Guided Web Cockpit).**

---

## 1. Prerequisites & Permissions

* **Runtime:** .NET 8 SDK / Runtime (or .NET 9), or Docker 24+.
* **Supported Databases:**
  * **SQL Server 2016+** (on-prem, Azure SQL, or Express/Developer)
  * **PostgreSQL 13+** (on-prem, RDS, or Azure Database for PostgreSQL)
* **Required Database Permissions:**
  * **Scan / Catalog:** `VIEW DEFINITION` / `SELECT` on system catalogs (`sys.tables`, `sys.foreign_keys`, `sys.triggers`, `sys.dm_db_log_space_usage` on SQL Server; `pg_class`, `pg_constraint`, `pg_trigger`, `pg_stat_replication`, `information_schema` on PostgreSQL).
  * **Archive & Purge:** `SELECT` and `DELETE` on target policy tables.
  * **Restore & Reseed:** `INSERT` on target tables, `ALTER` (required for `SET IDENTITY_INSERT ON` and `DBCC CHECKIDENT` on SQL Server), `CREATE` temporary tables (`#RestoreStage` / `TEMP TABLE`), and `USAGE` on PostgreSQL sequences (`setval(pg_get_serial_sequence(...))`).
* **Azure Blob Storage (optional):** `AZURE_STORAGE_CONNECTION_STRING` or Managed Identity (`DefaultAzureCredential` via `account_url`) with `Storage Blob Data Contributor` role.

---

## 2. End-to-End Architecture Flow

```mermaid
flowchart LR
    Config["Configure Rules<br/>(retention-policy.yaml / UI)"] --> Step1["Step 1: Scan & Preview<br/>(Kahn's DAG + Index/Trigger/Cascade Warnings)"]
    Step1 --> Step2["Step 2: Archive Backup<br/>(Parquet + Linked Blobs + SHA-256)"]
    Step2 --> Step3["Step 3: Dry-Run Test<br/>(0 Rows Deleted)"]
    Step3 --> Step4["Step 4: Live Safe Purge<br/>(Background Job + Log Guard)"]
    Step4 --> Step5["Step 5: Certify & Restore<br/>(Signed PDF + SQL Server/Postgres Restore)"]
    Step4 -. "If Step 2 skipped" .-> Step2
```

---

## 3. Annotated `retention-policy.yaml` Example

ProofPurge supports `${ENV_VAR_NAME}` secret substitution across database connection strings, Azure Storage credentials, and audit signing keys so plaintext secrets never live in YAML:

```yaml
version: "1.0"

target_database:
  driver: postgres # sqlserver | postgres
  connection_string: "${PROOFPURGE_DB_CONN}"

storage_sink:
  type: azure # local | azure
  local_path: "./archives"
  azure_connection_string: "${AZURE_STORAGE_CONNECTION_STRING}"
  # Or use Managed Identity instead of azure_connection_string:
  # account_url: "https://myaccount.blob.core.windows.net"
  container: "proofpurge-archives"
  access_tier: "Cool" # Hot | Cool | Cold | Archive

safety_thresholds:
  max_batch_size: 2000
  throttle_pause_ms: 1500
  max_transaction_log_percent: 65.0
  max_replication_lag_seconds: 3

audit:
  signing_key: "${PROOFPURGE_SIGNING_KEY}"

policies:
  - name: archive_old_orders
    description: "Purge closed orders older than 3 years and their linked invoice PDFs"
    root_table: Orders
    date_column: CreatedAt
    retention_cutoff: "3y"
    where_clause: "Status = 'CLOSED'"
    action: archive_and_purge
    cascade_children:
      - table: OrderItems
        foreign_key: OrderId
      - table: Shipments
        foreign_key: OrderId
    linked_blob_columns:
      - table: Orders
        path_column: InvoicePdfBlobPath
        provider: azure # local | azure
        container: "invoices"
        prefix: "2024"

blob_targets:
  - name: app_traces_and_media
    provider: azure # local | azure
    container: "app-traces"
    prefix: "logs"
    source_directory: "./uploads" # used when provider: local
    extensions: [".pdf", ".png", ".jpg", ".mp4", ".trace", ".log"]
    retention_cutoff: "90d"
    recursive: true
    archive_before_purge: true
```

---

## 4. Guided Web Cockpit (`proofpurge ui`)

By default, the Web Cockpit binds strictly to loopback (`127.0.0.1:5050`). When binding a non-loopback address such as `--host 0.0.0.0` inside Docker, ProofPurge enforces authentication via `PROOFPURGE_UI_TOKEN` (Bearer) or `PROOFPURGE_UI_USER` + `PROOFPURGE_UI_PASS` (HTTP Basic Auth):

```bash
# Local loopback only (default)
proofpurge ui --open

# Containerized / remote host (auth required)
PROOFPURGE_UI_TOKEN="change-me" proofpurge ui --host 0.0.0.0 --port 5050 -c retention-policy.yaml
```

### Guided 5-Step Wizard & Modals
* **`? Help` Modal:** Quickstart guide and safety guarantees.
* **`📋 All Policies` Modal:** Switch, create, or delete retention policies.
* **`⚙ Configure Rules` Modal:** Cascading table/column dropdowns and live foreign-key child auto-discovery.
* **`📦 Blob & File Storage` Modal:** Switch between **Local / NAS Folder** and **Azure Blob Storage** (`container` + `prefix`) to run **Scan**, **Archive ZIP**, **Dry-Run**, **Live Purge**, and **Restore Files**.
* **Step 1 — Scan & Preview:** Topological Leaf-to-Root deletion DAG, candidate counts, missing FK index warnings, `AFTER DELETE` trigger warnings, and `ON DELETE CASCADE` warnings.
* **Step 2 — Archive Backup:** Streams Parquet snapshots (to local disk or Azure Blob Storage) plus any `linked_blob_columns` files.
* **Step 3 — Dry-Run Test:** Simulates cascade deletion with zero database writes.
* **Step 4 — Live Safe Purge:** Non-blocking background job with real-time transaction log / WAL throttling and automatic pre-purge Parquet safety archival.
* **Step 5 — Certify & Restore:** Issues/verifies HMAC-SHA256 + QuestPDF certificates and restores Parquet snapshots (plus linked blobs) idempotently.

---

## 5. Blob & File Storage Module (`DataLifecycleEngine.BlobStorage`)

`DataLifecycleEngine.BlobStorage` manages unstructured files (PDFs, images, videos, trace & log files) through a unified `IStorageProvider` abstraction:

* **`LocalFileStorageProvider`:** Scans, archives, purges, and restores files on local disks or mounted NAS shares (`--provider local --dir ./uploads`).
* **`AzureBlobStorageProvider`:** Connects via `AZURE_STORAGE_CONNECTION_STRING` or Managed Identity (`DefaultAzureCredential`), supporting virtual folder prefixes (`--prefix`) and optional target access tiers (`Cool`, `Cold`, `Archive`).
* **Idempotent Restore:** Restoring from `.blobs.zip` skips any file or blob that already exists at the destination.
* **Database-Column-to-Blob Linking (`linked_blob_columns`):** Automatically archives, deletes, and restores external blobs referenced by database columns (e.g., `Orders.InvoicePdfBlobPath -> invoices`) alongside their parent rows.

### Blob Storage CLI Examples
```bash
# Scan local NAS folder
proofpurge blobs -a scan --provider local --dir ./uploads --ext .pdf,.png,.mp4,.trace --cutoff 90d

# Scan and archive an Azure Blob container prefix
proofpurge blobs -a archive --provider azure --container invoices --prefix 2024/pdfs --cutoff 180d -c retention-policy.yaml

# Dry-run and live purge against Azure Blob Storage
proofpurge blobs -a dry-run --provider azure --container invoices --prefix 2024/pdfs -c retention-policy.yaml
proofpurge blobs -a purge --provider azure --container invoices --prefix 2024/pdfs --force -c retention-policy.yaml

# Idempotent restore from latest snapshot (skips blobs that already exist)
proofpurge blobs -a restore --provider azure --container invoices --prefix 2024/pdfs -c retention-policy.yaml

# Or restore from an explicit .blobs.zip archive file
proofpurge blobs -a restore -f ./archives/blobs/app_traces_and_media/20261205_120000.blobs.zip --provider azure --container invoices -c retention-policy.yaml
```

---

## 6. Complete CLI Reference (`proofpurge`)

| Command | Purpose | Example |
| :--- | :--- | :--- |
| **`ui`** | Launches the Web Cockpit (`127.0.0.1:5050` default; auth required on `0.0.0.0`) | `proofpurge ui --open` |
| **`init`** | Interactive CLI wizard with live FK auto-discovery | `proofpurge init -o retention-policy.yaml` |
| **`scan`** | Read-only schema, bloat, missing index, trigger & cascade check | `proofpurge scan -c retention-policy.yaml` |
| **`archive`** | Exports cascade candidates to Parquet + linked blobs + SHA-256 | `proofpurge archive -c retention-policy.yaml` |
| **`purge`** | Zero-lock micro-batch deletion (`--dry-run`, `--live`, `--resume`, `--certify`) | `proofpurge purge --live --force --certify -c retention-policy.yaml` |
| **`restore`** | Idempotent dialect-aware restore from Parquet + linked blobs | `proofpurge restore -f <file.parquet> -t Orders -c retention-policy.yaml` |
| **`certify`** | Generates (`--run-id`) or verifies (`--verify`) signed JSON & PDF certificates | `proofpurge certify --run-id RUN-20261205 -c retention-policy.yaml` |
| **`blobs`** | Scans, archives (ZIP+SHA256), purges & restores local/Azure blobs | `proofpurge blobs -a scan --provider azure --container invoices` |

### Compliance Certification CLI Examples
```bash
# Generate standalone JSON + QuestPDF certificates tied to a specific purge run ID
proofpurge certify --run-id RUN-20261205 -c retention-policy.yaml -o ./audit-certificates

# Verify certificate signature and Parquet archive SHA-256 integrity
proofpurge certify --verify ./audit-certificates/archive_old_orders_CERT-RUN-20261205.audit.json
```

---

## 7. SQL Server & PostgreSQL Restore, Edge Cases & Safety Guarantees

* **Dialect-Aware Idempotent Restore & Sequence Reseeding:**
  * **Parquet Type Normalization (`ParquetRestoreHelper`):** Normalizes `Parquet.Net` `ReadOnlyMemory<char>` and `ReadOnlyMemory<byte>` fields into standard `string` and `byte[]` `DataTable` columns before bulk staging.
  * **SQL Server (`SqlServerParquetRestorer`):** Stages Parquet rows into `#RestoreStage` via `SqlBulkCopy`, merges missing rows using `NOT EXISTS` across single or composite primary keys (`SET IDENTITY_INSERT ON/OFF`), and runs `DBCC CHECKIDENT ('<schema>.<table>', RESEED)` so subsequent live inserts never collide.
  * **PostgreSQL (`PostgresParquetRestorer`):** Stages Parquet rows into a session `TEMP TABLE` via `NpgsqlBinaryImporter` (`COPY ... FROM STDIN (FORMAT BINARY)`), inserts missing rows with `INSERT INTO ... OVERRIDING SYSTEM VALUE SELECT ... ON CONFLICT (<pk_columns>) DO NOTHING`, and automatically reseeds serial/identity sequences via `SELECT setval(pg_get_serial_sequence('"<schema>"."<table>"', '<pk_col>'), COALESCE(MAX("<pk_col>"), 1)) FROM "<schema>"."<table>";`.
* **Schema Drift Protection on Restore:** Intersects archived Parquet columns with live target table columns—dropped columns are skipped with a warning, and newly added nullable/default columns are populated by the database.
* **Self-Referencing Foreign Keys:** `TopologicalSorter` isolates self-referencing FKs (e.g., `Employees.ManagerId -> Employees.Id`) without failing cycle detection; purges delete bottom-up by hierarchy depth, and restores sort rows top-down (parents before children).
* **Trigger & `ON DELETE CASCADE` Inspection:** `proofpurge scan` and Web Cockpit Step 1 inspect `sys.triggers`/`sys.foreign_keys` (SQL Server) and `pg_trigger`/`pg_constraint` (PostgreSQL) to warn operators before purging.
* **Crash Resilience (`SqliteCheckpointStore`):** Checkpoints batch progress in `./checkpoints/purge_state.db` (SQLite WAL mode) after every micro-batch so interrupted runs resume cleanly via `--resume`.
* **Commercial Licensing (`LicenseGuard`):** Asymmetric **ECDSA P-256** verification (`PROOFPURGE_LICENSE_KEY`), **7-day grace period**, **SQLite monotonic clock-rollback guard**, and automatic organization/license stamping onto QuestPDF audit certificates (enforced when `PROOFPURGE_REQUIRE_LICENSE=true`).

---

## 8. Automated & End-to-End Testing

* **.NET Unit & Integration Suite (`39 / 39` passing):**
  ```bash
  dotnet test DataLifecycleEngine.slnx
  ```
  Covers `TopologicalSorter` (including self-referencing FKs), `SqlServerParquetRestorer` & `PostgresParquetRestorer` (composite PKs, `OVERRIDING SYSTEM VALUE`, `ON CONFLICT DO NOTHING`, `setval` sequence reseeding), schema-drift reconciliation, mocked `AzureBlobStorageProvider` HTTP transport, `${ENV_VAR}` secret expansion, `UiAuthHelper` (`--host 0.0.0.0` auth), `AuditCryptographer`, `AdaptiveCascadePurger`, and `LicenseGuard`.
* **Playwright Browser End-to-End Suite (`demo-playwright/`):**
  ```bash
  # 1. Seed the 40,000-row SQL Server demo baseline (5,000 accounts, 2,500 purgeable)
  sqlcmd -S .\SQLEXPRESS -E -i test/fixtures/sqlserver-schema.sql

  # 2. Run the full Chromium E2E wizard (Help -> Policies -> Rules -> 5-Step Purge -> Certify -> Restore All 20,000 rows)
  cd demo-playwright && npm test
  ```
* **Local Azure Blob Testing (Azurite):**
  ```bash
  docker run --name azurite -p 10000:10000 -d mcr.microsoft.com/azure-storage/azurite azurite-blob --blobHost 0.0.0.0
  export AZURE_STORAGE_CONNECTION_STRING="UseDevelopmentStorage=true"
  proofpurge blobs -a scan --provider azure --container invoices --prefix 2024
  ```
