# ProofPurge — Complete End-to-End Functionality Guide

> **Autonomous, Zero-Downtime Database Archiving, Foreign-Key Cascade Purging, 1-Click Idempotent Restore, and Cryptographic Compliance Engine (CLI + Guided Web Cockpit).**

---

## 1. What ProofPurge Does (In Simple Words)

ProofPurge helps organizations shrink large, expensive relational databases safely without freezing live applications:
1. **Finds Old Data & Dependencies:** Connects to SQL Server or PostgreSQL, maps foreign-key relationships, warns about missing indexes, and computes the exact safe deletion order (deepest child tables first, root parent last).
2. **Compresses & Backs Up First (Apache Parquet):** Copies matching old records into Snappy-compressed `.parquet` files (80–90% smaller) with SHA-256 checksums before deleting anything.
3. **Deletes Without Locks (Micro-Batches):** Deletes in 2,000-row micro-batches while monitoring transaction log space in real time and pausing automatically if log utilization crosses safety thresholds.
4. **Restores Only Deleted Data in 1 Click:** Restores archived records back into the database in Parent $\to$ Child order with original IDs preserved, safely skipping any rows that already exist.
5. **Proves Legal Compliance (QuestPDF + HMAC-SHA256):** Issues tamper-evident, digitally signed PDF and JSON certificates for **GDPR Article 17**, **India DPDP Act 2023**, and **HIPAA** audits.

---

## 2. End-to-End Architecture Flow

```mermaid
flowchart LR
    Config["Configure Rules<br/>(UI Modal / init CLI)"] --> Step1["Step 1: Scan & Preview<br/>(Kahn's DAG + Index Warnings)"]
    Step1 --> Step2["Step 2: Archive Backup<br/>(Snappy Parquet + SHA-256)"]
    Step2 --> Step3["Step 3: Dry-Run Test<br/>(0 Rows Deleted)"]
    Step3 --> Step4["Step 4: Live Safe Purge<br/>(Background Job + Log Guard)"]
    Step4 --> Step5["Step 5: Certify & Restore<br/>(Signed PDF + 1-Click Restore)"]
    Step4 -. "If Step 2 skipped" .-> Step2
```

---

## 3. Guided Web Cockpit (`proofpurge ui --open`)

Launch the browser UI from any folder (auto-creates `retention-policy.yaml` if `-c` is omitted):

```powershell
proofpurge ui --open
```

### A. Clean Header & Popup Modals
* **`? Help` Popup:** Concise 5-step quickstart guide and safety explanations.
* **`📋 All Policies` Popup:** Lists every policy in your YAML config (`Name`, `Root Table`, `Date Column`, `Cutoff`, `Filter`) with **Select**, **Delete**, and **`+ New Policy`** buttons.
* **`⚙ Configure Rules` Popup:**
  * **Cascading Dropdowns:** Selecting **Root Table** automatically loads all columns for that table in **Date / Timestamp Column** (sorting date/time columns to the top with `★ Date`).
  * **Auto-Discovered Cascade Preview:** Live preview shows all linked child/grandchild tables (`Orders (AccountId → Accounts) · OrderItems (OrderId → Orders)`), and **Save Rules** automatically updates `cascade_children` in the YAML file.

### B. 5-Step Guided Purge Wizard
1. **Step 1 — Scan & Preview:** Read-only catalog scan showing the topological Leaf $\to$ Root pipeline, estimated table sizes, exact candidate purge counts, and missing foreign-key index warnings.
2. **Step 2 — Archive Backup:** Streams candidate rows into Snappy-compressed `.parquet` files under `./archives/<policy_name>/` with SHA-256 checksums.
3. **Step 3 — Dry-Run Test:** Simulates the purge across all cascade tables and verifies exact row counts with zero database modifications.
4. **Step 4 — Live Safe Purge:**
   * Runs as a **non-blocking background job** (`202 Accepted` + `GET /api/purge/job` polling every `350ms`) so large purges never time out the browser and survive page refreshes.
   * **Pre-Purge Parquet Safety Guard:** If Step 2 was skipped, ProofPurge automatically archives all candidate tables to Parquet before deleting a single row.
5. **Step 5 — Certify & Restore:**
   * **Issue & Verify Certificate:** Generates `.audit.pdf` and `.audit.json` in `./audit-certificates/`, provides a **Download PDF Certificate** link, and runs **Verify Authenticity** (`PASS` / `AUTHENTIC` / `INTACT`).
   * **Parquet Snapshots Table (Restore Order & Hierarchy):** Lists each table's latest snapshot sorted in exact Parent $\to$ Child restore order (`1 · Root Parent`, `2 · Child of Accounts`, `3 · Child of Orders`, etc.).
   * **`↻ Restore All Deleted Data`:** Restores all tables in strict Parent $\to$ Child order, inserting **only missing/deleted rows** via `#RestoreStage` + `NOT EXISTS` (preserving original primary key IDs and skipping existing rows).

---

## 4. Complete CLI Reference (`proofpurge`)

| Command | Purpose | Example |
| :--- | :--- | :--- |
| **`ui`** | Launches the ProofPurge Web Cockpit (`http://localhost:5050`) | `proofpurge ui --open` |
| **`init`** | Interactive CLI wizard with live FK auto-discovery | `proofpurge init -o retention-policy.yaml` |
| **`scan`** | Read-only schema, bloat, missing index & DAG check | `proofpurge scan -c retention-policy.yaml` |
| **`archive`** | Exports cascade candidates to Snappy Parquet + SHA-256 | `proofpurge archive -c retention-policy.yaml` |
| **`purge`** | Zero-lock micro-batch deletion (`--dry-run`, `--live`, `--resume`, `--certify`) | `proofpurge purge --live --force --certify -c retention-policy.yaml` |
| **`restore`** | Idempotent 1-table restore from Parquet with identity preservation | `proofpurge restore -f <file.parquet> -t Accounts -c retention-policy.yaml` |
| **`certify`** | Generates or verifies signed JSON & QuestPDF audit certificates | `proofpurge certify --verify <file.audit.json>` |
| **`blobs`** | Scans, archives (ZIP+SHA256), purges & restores PDF/image/video/trace files | `proofpurge blobs -a scan --dir ./uploads` |

---

## 4B. Separate Blob & File Storage Module (`DataLifecycleEngine.BlobStorage`)

For unstructured files (PDFs, images, videos, trace & log files) stored on disk or NAS:
* **Decoupled Project:** `src/DataLifecycleEngine.BlobStorage` (`BlobLifecycleEngine`).
* **Web Cockpit Modal (`📦 Blob & File Storage`):** Configure folder path, extensions (`.pdf, .png, .jpg, .mp4, .trace, .log`), and age cutoff (`90d`), then run **Scan**, **Archive ZIP**, **Dry-Run**, **Live Purge**, or **Restore Files**.
* **Safety & Idempotency:** Auto-archives matching files into compressed `.blobs.zip` with SHA-256 checksums before live deletion, and restores only missing/deleted files without overwriting existing ones.

---

## 5. Core Safety, Resilience & Licensing Guarantees

* **Topological Cascade Safety (`TopologicalSorter`):** Uses Kahn's algorithm with cycle detection so deepest children (`OrderItems`, `Shipments`) are always purged before parents (`Orders`, `Accounts`).
* **Transaction Log Vitals Sentinel (`SqlServerVitalsMonitor` / `PostgresVitalsMonitor`):** Samples `sys.dm_db_log_space_usage` (or `pg_stat_replication`) before every micro-batch and pauses automatically when utilization exceeds `max_transaction_log_percent` (default `65%`).
* **Crash Resilience (`SqliteCheckpointStore`):** Checkpoints progress in `./checkpoints/purge_state.db` (WAL mode) after each batch so interrupted jobs resume cleanly via `--resume`.
* **Idempotent Reverse Restore (`ParquetRestorer`):** Uses a `#RestoreStage` temp table + `NOT EXISTS` on primary keys + `SET IDENTITY_INSERT ON` so duplicate clicks or partial purges never cause primary-key violations.
* **Commercial Licensing (`LicenseGuard`):** Asymmetric **ECDSA P-256** verification (`PROOFPURGE_LICENSE_KEY`), **7-day grace period**, **SQLite monotonic clock-rollback guard**, and automatic organization/license stamping onto QuestPDF certificates. Enabled strictly via `PROOFPURGE_REQUIRE_LICENSE=true` in commercial Docker deployments.

---

## 6. Automated Testing & Verification

* **.NET Unit & Integration Suite (`dotnet test DataLifecycleEngine.slnx`):** **26 / 26 tests passing** (`TopologicalSorterTests`, `ParquetReflectionTest`, `ParquetUntypedRoundtripTest`, `PurgerTests`, `AuditTests`, `LicenseGuardTests`).
* **Playwright End-to-End Browser Suite (`demo-playwright/`):** Full automated Chromium walkthrough verifying Help Modal $\to$ All Policies Modal $\to$ Configure Rules Modal (cascading dropdowns) $\to$ 5-Step Guided Wizard (Scan, Archive, Dry-Run, Live Purge, Certify, Verify, Restore All `20,000` rows).
* **CI/CD Pipeline:** Automated multi-OS build and test workflow on Ubuntu and Windows at [.github/workflows/build-and-test.yml](file:///d:/AntiGravity/Project%20DB/.github/workflows/build-and-test.yml).
