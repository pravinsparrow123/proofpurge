'use client';

import { useState } from 'react';
import Link from 'next/link';

type SetupTab = 'cockpit' | 'cli' | 'docker';

function CopyCode({ code }: { code: string }) {
  const [copied, setCopied] = useState(false);

  const handleCopy = async () => {
    try {
      await navigator.clipboard.writeText(code);
      setCopied(true);
      setTimeout(() => setCopied(false), 1800);
    } catch {
      setCopied(false);
    }
  };

  return (
    <div className="code-block">
      <button type="button" className="copy-btn" onClick={handleCopy}>
        {copied ? 'Copied' : 'Copy'}
      </button>
      <pre>{code}</pre>
    </div>
  );
}

export function DocsContent() {
  const [tab, setTab] = useState<SetupTab>('cockpit');

  const yamlSnippet = `version: "1.0"

target_database:
  driver: postgres # sqlserver | postgres
  connection_string: "\${PROOFPURGE_DB_CONN}"

storage_sink:
  type: azure # local | azure (Azure requires Pro or Enterprise)
  local_path: "./archives"
  azure_connection_string: "\${AZURE_STORAGE_CONNECTION_STRING}"
  container: "proofpurge-archives"
  access_tier: "Cool" # Hot | Cool | Cold | Archive

safety_thresholds:
  max_batch_size: 2000
  throttle_pause_ms: 1500
  max_transaction_log_percent: 65.0

audit:
  signing_key: "\${PROOFPURGE_SIGNING_KEY}"

policies:
  - name: archive_old_orders
    root_table: Orders
    date_column: CreatedAt
    retention_cutoff: "3y"
    where_clause: "Status = 'CLOSED'"
    action: archive_and_purge`;

  const envSnippet = `# PostgreSQL connection string
export PROOFPURGE_DB_CONN="Host=db.company.com;Port=5432;Database=app_prod;Username=proofpurge_svc;Password=***"

# Or SQL Server connection string
export PROOFPURGE_DB_CONN="Server=tcp:db.company.com,1433;Database=AppProd;User Id=proofpurge_svc;Password=***;Encrypt=True;"

# Optional: Activate Pro or Enterprise license
export PROOFPURGE_LICENSE_KEY="pp_v1...."

# Step 1: Verify connectivity, FKs, indexes, triggers & ON DELETE CASCADE
proofpurge scan -c retention-policy.yaml`;

  const pipelineSnippet = `# 1. Read-only scan (FK DAG, missing indexes, triggers, cascades)
proofpurge scan -c retention-policy.yaml

# 2. Stream candidate rows to Snappy Parquet + SHA-256 (plus linked blobs)
proofpurge archive -c retention-policy.yaml

# 3. Dry-run simulation (0 rows deleted)
proofpurge purge --dry-run -c retention-policy.yaml

# 4. Live micro-batched purge (resumable via --resume)
proofpurge purge --live --force --certify -c retention-policy.yaml

# 5. Generate & verify standalone compliance certificate
proofpurge certify --run-id RUN-20261205 -c retention-policy.yaml
proofpurge certify --verify ./audit-certificates/archive_old_orders_CERT-RUN-20261205.audit.json

# 6. Idempotent restore (SQL Server DBCC CHECKIDENT / Postgres setval reseed)
proofpurge restore -f ./archives/archive_old_orders/Orders_20261205.parquet -t Orders -c retention-policy.yaml`;

  return (
    <>
      <header className="docs-hero">
        <div className="parallax-photo-wrap">
          <div className="parallax-photo" />
        </div>
        <div className="matte-scrim" />
        <div style={{ position: 'relative', zIndex: 2, maxWidth: '820px' }}>
          <div className="eyebrow" style={{ marginBottom: '14px' }}>End-to-End Setup Guide</div>
          <h1 style={{ fontSize: 'clamp(2rem, 3.8vw, 3rem)', lineHeight: 1.12, marginBottom: '12px' }}>
            Connect Your Database &amp; Run Your First Safe Purge
          </h1>
          <p style={{ color: 'var(--muted)', fontSize: '1.02rem' }}>
            Configure SQL Server or PostgreSQL, set least-privilege permissions, verify foreign-key cascades, archive to Parquet or Azure Blob Storage, and issue signed compliance certificates.
          </p>
        </div>
      </header>

      <div className="docs-wrap">
        <aside className="docs-toc">
          <div className="docs-toc-title">On This Page</div>
          <a href="#connect">1. Connect Your Database</a>
          <a href="#permissions">2. Required DB Permissions</a>
          <a href="#config">3. Policy &amp; Secret Config</a>
          <a href="#pipeline">4. End-to-End Pipeline</a>
          <a href="#blobs">5. Azure &amp; Local Blobs</a>
          <a href="#license">6. License Activation</a>
          <div className="docs-toc-title" style={{ marginTop: '10px' }}>Downloads</div>
          <Link href="/docs/installation">Install &amp; Binaries →</Link>
        </aside>

        <div className="docs-body">
          <section id="connect" className="docs-section">
            <h2>1. Connect ProofPurge to Your Database</h2>
            <p>Choose the setup workflow that matches your environment:</p>

            <div className="sim-tabs" style={{ marginBottom: '16px' }}>
              <button type="button" className={`sim-tab ${tab === 'cockpit' ? 'active' : ''}`} onClick={() => setTab('cockpit')}>
                Guided Web Cockpit
              </button>
              <button type="button" className={`sim-tab ${tab === 'cli' ? 'active' : ''}`} onClick={() => setTab('cli')}>
                Interactive CLI Wizard
              </button>
              <button type="button" className={`sim-tab ${tab === 'docker' ? 'active' : ''}`} onClick={() => setTab('docker')}>
                Docker &amp; Env Secrets
              </button>
            </div>

            {tab === 'cockpit' && (
              <>
                <ul className="docs-step-list">
                  <li><strong>Step 1:</strong> Launch the local Cockpit (<code>127.0.0.1:5050</code>). A starter <code>retention-policy.yaml</code> is created automatically if missing.</li>
                  <li><strong>Step 2:</strong> Click <strong>Configure Rules</strong> → select <code>sqlserver</code> or <code>postgres</code> → paste your connection string → click <strong>Load Tables from DB</strong>.</li>
                  <li><strong>Step 3:</strong> Select your <strong>Root Table</strong>, <strong>Date Column</strong>, and <strong>Retention Cutoff</strong> (e.g. <code>3y</code>). Child tables are auto-discovered from foreign keys.</li>
                </ul>
                <CopyCode code={`proofpurge ui --open`} />
              </>
            )}

            {tab === 'cli' && (
              <>
                <ul className="docs-step-list">
                  <li><strong>Step 1:</strong> Run the interactive prompt wizard to generate <code>retention-policy.yaml</code>.</li>
                  <li><strong>Step 2:</strong> Verify catalog connectivity, candidate counts, and warnings with <code>proofpurge scan</code>.</li>
                </ul>
                <CopyCode code={`proofpurge init -o retention-policy.yaml\nproofpurge scan -c retention-policy.yaml`} />
              </>
            )}

            {tab === 'docker' && (
              <>
                <ul className="docs-step-list">
                  <li><strong>Step 1:</strong> Store database, Azure, and signing secrets in environment variables using <code>${'{ENV_VAR}'}</code> placeholders in YAML.</li>
                  <li><strong>Step 2:</strong> For remote Cockpit access (<code>--host 0.0.0.0</code>, Enterprise plan), set <code>PROOFPURGE_UI_TOKEN</code> or Basic Auth credentials.</li>
                </ul>
                <CopyCode code={envSnippet} />
              </>
            )}
          </section>

          <section id="permissions" className="docs-section">
            <h2>2. Required Database Permissions</h2>
            <p>Create a dedicated service account (e.g. <code>proofpurge_svc</code>) with only the permissions needed for each stage:</p>
            <table className="docs-table">
              <thead>
                <tr>
                  <th>Stage</th>
                  <th>SQL Server 2016+</th>
                  <th>PostgreSQL 13+</th>
                </tr>
              </thead>
              <tbody>
                <tr>
                  <td><strong>Scan &amp; Vitals</strong></td>
                  <td><code>VIEW DEFINITION</code> / <code>SELECT</code> on <code>sys.tables</code>, <code>sys.foreign_keys</code>, <code>sys.triggers</code>, <code>sys.dm_db_log_space_usage</code></td>
                  <td><code>SELECT</code> on <code>pg_class</code>, <code>pg_constraint</code>, <code>pg_trigger</code>, <code>pg_stat_replication</code>, <code>information_schema</code></td>
                </tr>
                <tr>
                  <td><strong>Archive &amp; Purge</strong></td>
                  <td><code>SELECT</code> and <code>DELETE</code> on target policy tables</td>
                  <td><code>SELECT</code> and <code>DELETE</code> on target policy tables</td>
                </tr>
                <tr>
                  <td><strong>Restore &amp; Reseed</strong></td>
                  <td><code>INSERT</code>, <code>#RestoreStage</code> temp tables, <code>ALTER</code> (for <code>IDENTITY_INSERT</code> &amp; <code>DBCC CHECKIDENT</code>)</td>
                  <td><code>INSERT</code>, <code>TEMP TABLE</code>, <code>USAGE</code> on sequences (for <code>setval(pg_get_serial_sequence(...))</code>)</td>
                </tr>
              </tbody>
            </table>
          </section>

          <section id="config" className="docs-section">
            <h2>3. Annotated Policy &amp; Secret Configuration</h2>
            <p>Use <code>${'{ENV_VAR_NAME}'}</code> placeholders so credentials never live in plaintext YAML:</p>
            <CopyCode code={yamlSnippet} />
          </section>

          <section id="pipeline" className="docs-section">
            <h2>4. End-to-End Purge, Certify &amp; Restore Commands</h2>
            <p>Run the full lifecycle safely from scan to cryptographic verification and 1-click restore:</p>
            <CopyCode code={pipelineSnippet} />
          </section>

          <section id="blobs" className="docs-section">
            <h2>5. Azure Blob Storage &amp; Local NAS Files</h2>
            <p>
              Manage unstructured files (PDFs, images, videos, trace &amp; log files) with <code>proofpurge blobs</code>. Supports both auto-latest snapshot restore and explicit <code>-f</code> archive paths:
            </p>
            <CopyCode code={`# Scan & archive Azure Blob container prefix (Pro / Enterprise)\nproofpurge blobs -a archive --provider azure --container invoices --prefix 2024/pdfs -c retention-policy.yaml\n\n# Idempotent restore from latest snapshot (skips existing blobs)\nproofpurge blobs -a restore --provider azure --container invoices --prefix 2024/pdfs -c retention-policy.yaml\n\n# Or restore from an explicit .blobs.zip file\nproofpurge blobs -a restore -f ./archives/blobs/media/snapshot.blobs.zip --provider local --dir ./uploads`} />
          </section>

          <section id="license" className="docs-section">
            <h2>6. Plan Activation &amp; Token Verification</h2>
            <p>
              Check your active plan, expiration date, and unlocked entitlements in the{' '}
              <Link href="/login" style={{ color: 'var(--sand)' }}>Customer Login Portal</Link>, then export your signed <code>pp_v1</code> token in the environment running ProofPurge:
            </p>
            <CopyCode code={`export PROOFPURGE_LICENSE_KEY="pp_v1.eyJsaWNlbnNlSWQiOi..."`} />
          </section>
        </div>
      </div>
    </>
  );
}
