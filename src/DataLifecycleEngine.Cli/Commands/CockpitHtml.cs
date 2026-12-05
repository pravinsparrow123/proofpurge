namespace DataLifecycleEngine.Cli.Commands;

internal static class CockpitHtml
{
    public const string Html = """
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>ProofPurge Cockpit — Guided Data Lifecycle Wizard</title>
  <style>
    :root {
      --bg: #0b1120;
      --panel: #111827;
      --panel-border: #1f2937;
      --text: #f3f4f6;
      --muted: #9ca3af;
      --accent: #38bdf8;
      --green: #22c55e;
      --amber: #f59e0b;
      --red: #ef4444;
      --purple: #a855f7;
    }
    * { box-sizing: border-box; }
    body {
      margin: 0;
      font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif;
      background: var(--bg);
      color: var(--text);
      line-height: 1.5;
    }
    header {
      background: #0f172a;
      border-bottom: 1px solid var(--panel-border);
      padding: 14px 28px;
      display: flex;
      justify-content: space-between;
      align-items: center;
      flex-wrap: wrap;
      gap: 12px;
    }
    .brand { display: flex; align-items: center; gap: 10px; }
    .brand h1 { margin: 0; font-size: 20px; letter-spacing: 0.3px; }
    .badge {
      font-size: 11px;
      padding: 3px 9px;
      border-radius: 999px;
      background: rgba(56, 189, 248, 0.15);
      color: var(--accent);
      border: 1px solid rgba(56, 189, 248, 0.35);
      font-weight: 600;
    }
    .container { max-width: 1100px; margin: 24px auto; padding: 0 20px; }
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(210px, 1fr)); gap: 12px; margin-bottom: 20px; }
    .card {
      background: var(--panel);
      border: 1px solid var(--panel-border);
      border-radius: 10px;
      padding: 14px 16px;
    }
    .card-label { font-size: 11px; color: var(--muted); text-transform: uppercase; letter-spacing: 0.6px; }
    .card-value { font-size: 18px; font-weight: 700; margin-top: 4px; }

    /* Stepper */
    .stepper {
      display: grid;
      grid-template-columns: repeat(5, 1fr);
      gap: 8px;
      margin-bottom: 18px;
    }
    .step-tab {
      background: var(--panel);
      border: 1px solid var(--panel-border);
      border-radius: 10px;
      padding: 10px 12px;
      cursor: pointer;
      text-align: left;
      color: var(--muted);
      transition: all 0.15s ease;
    }
    .step-tab:hover { border-color: #334155; color: var(--text); }
    .step-tab.active {
      border-color: var(--accent);
      background: rgba(56, 189, 248, 0.1);
      color: var(--text);
    }
    .step-tab.done {
      border-color: rgba(34, 197, 94, 0.45);
      color: #86efac;
    }
    .step-num { font-size: 11px; text-transform: uppercase; letter-spacing: 0.5px; opacity: 0.85; display: block; }
    .step-title { font-size: 13.5px; font-weight: 700; }

    /* Wizard Card */
    .wizard-card {
      background: var(--panel);
      border: 1px solid var(--panel-border);
      border-radius: 12px;
      padding: 22px;
      margin-bottom: 20px;
    }
    .wizard-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 16px; flex-wrap: wrap; margin-bottom: 16px; }
    .wizard-head h2 { margin: 0 0 4px 0; font-size: 18px; color: var(--accent); }
    .wizard-desc { font-size: 13.5px; color: var(--muted); margin: 0; }
    .wizard-footer {
      display: flex;
      justify-content: space-between;
      align-items: center;
      margin-top: 20px;
      padding-top: 14px;
      border-top: 1px solid var(--panel-border);
    }

    button, .btn-link {
      border: none;
      border-radius: 8px;
      padding: 10px 16px;
      font-size: 13.5px;
      font-weight: 600;
      cursor: pointer;
      color: #0b1120;
      text-decoration: none;
      display: inline-flex;
      align-items: center;
      gap: 6px;
      transition: opacity 0.15s ease, transform 0.05s ease;
    }
    button:hover, .btn-link:hover { opacity: 0.92; }
    button:active { transform: translateY(1px); }
    button:disabled { opacity: 0.45; cursor: not-allowed; }
    .btn-sm { padding: 6px 12px; font-size: 12.5px; border-radius: 6px; }
    .btn-ghost { background: #1e293b; color: var(--text); border: 1px solid #334155; }
    .btn-scan { background: var(--accent); }
    .btn-archive { background: #34d399; }
    .btn-dry { background: var(--amber); }
    .btn-live { background: #fb7185; }
    .btn-certify { background: #c084fc; }
    .btn-verify { background: var(--green); }
    .btn-restore { background: #60a5fa; }
    .btn-danger { background: rgba(239, 68, 68, 0.2); color: #fca5a5; border: 1px solid rgba(239, 68, 68, 0.4); }

    .dag-flow { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; margin-bottom: 14px; }
    .dag-node {
      padding: 6px 12px;
      border-radius: 6px;
      background: #1e293b;
      border: 1px solid #334155;
      font-size: 13px;
      font-weight: 600;
    }
    .dag-node.root { border-color: #fb7185; color: #fda4af; }
    .dag-arrow { color: var(--muted); font-weight: 700; }

    table { width: 100%; border-collapse: collapse; font-size: 13px; }
    th, td { text-align: left; padding: 10px 12px; border-bottom: 1px solid var(--panel-border); }
    th { color: var(--muted); font-weight: 600; font-size: 12px; text-transform: uppercase; }

    .warn-box {
      margin-top: 12px;
      padding: 10px 14px;
      border-radius: 8px;
      background: rgba(245, 158, 11, 0.12);
      border: 1px solid rgba(245, 158, 11, 0.35);
      color: #fcd34d;
      font-size: 13px;
    }
    .ok-box {
      margin-top: 12px;
      padding: 12px 14px;
      border-radius: 8px;
      background: rgba(34, 197, 94, 0.12);
      border: 1px solid rgba(34, 197, 94, 0.35);
      color: #86efac;
      font-size: 13px;
    }
    .mono { font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace; font-size: 12px; word-break: break-all; }
    .status-pill {
      display: inline-block;
      padding: 2px 8px;
      border-radius: 999px;
      font-size: 11px;
      font-weight: 700;
      background: rgba(34, 197, 94, 0.18);
      color: #4ade80;
    }

    /* Modals */
    .modal-backdrop {
      position: fixed;
      inset: 0;
      background: rgba(2, 6, 23, 0.78);
      backdrop-filter: blur(4px);
      display: none;
      align-items: center;
      justify-content: center;
      padding: 20px;
      z-index: 100;
    }
    .modal-backdrop.open { display: flex; }
    .modal {
      background: var(--panel);
      border: 1px solid #334155;
      border-radius: 12px;
      width: 100%;
      max-width: 820px;
      max-height: 88vh;
      overflow-y: auto;
      padding: 22px;
      box-shadow: 0 24px 60px rgba(0, 0, 0, 0.55);
    }
    .modal-head {
      display: flex;
      justify-content: space-between;
      align-items: center;
      margin-bottom: 14px;
      padding-bottom: 10px;
      border-bottom: 1px solid var(--panel-border);
    }
    .modal-head h2 { margin: 0; font-size: 17px; color: var(--accent); }
    .form-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
      gap: 12px;
    }
    .field label { display: block; font-size: 12px; color: var(--muted); margin-bottom: 4px; font-weight: 600; }
    .field input, .field select {
      width: 100%;
      padding: 8px 10px;
      border-radius: 6px;
      border: 1px solid #334155;
      background: #0f172a;
      color: var(--text);
      font-size: 13px;
    }
    .help-item {
      background: #0f172a;
      border: 1px solid var(--panel-border);
      border-radius: 8px;
      padding: 12px 14px;
      margin-bottom: 10px;
      font-size: 13px;
    }
    .help-item strong { color: var(--accent); display: block; margin-bottom: 2px; }
  </style>
</head>
<body>
  <header>
    <div class="brand">
      <h1>ProofPurge Cockpit</h1>
      <span class="badge" data-testid="driver-badge">Loading...</span>
      <span class="badge" style="background:rgba(168,85,247,0.15); color:#d8b4fe; border-color:rgba(168,85,247,0.35);" data-testid="license-badge">Community</span>
    </div>
    <div style="display:flex; align-items:center; gap:8px; flex-wrap:wrap;">
      <button class="btn-ghost btn-sm" data-testid="btn-help" onclick="openModal('help-modal')">? Help</button>
      <button class="btn-ghost btn-sm" data-testid="btn-blobs-modal" onclick="openBlobsModal()">📦 Blob &amp; File Storage</button>
      <button class="btn-ghost btn-sm" data-testid="btn-policies-modal" onclick="openPoliciesModal()">📋 All Policies (<span data-testid="policy-count">1</span>)</button>
      <button class="btn-ghost btn-sm" data-testid="btn-toggle-setup" onclick="openSetupModal()">⚙ Configure Rules</button>
    </div>
  </header>

  <main class="container">
    <!-- Compact Status Strip -->
    <div class="grid">
      <div class="card">
        <div class="card-label">Active Policy</div>
        <div style="margin-top:6px;">
          <select id="policy-select" data-testid="policy-select" onchange="selectPolicy()" style="width:100%; padding:6px 8px; border-radius:6px; border:1px solid #334155; background:#0f172a; color:var(--text); font-size:13.5px; font-weight:600;"></select>
        </div>
        <div style="display:none;" data-testid="policy-name">—</div>
      </div>
      <div class="card">
        <div class="card-label">Root Table &amp; Cutoff</div>
        <div class="card-value" style="font-size: 15px;" data-testid="policy-rule">—</div>
      </div>
      <div class="card">
        <div class="card-label">Transaction Log Usage</div>
        <div class="card-value" data-testid="log-usage">—</div>
      </div>
      <div class="card">
        <div class="card-label">Wizard Status</div>
        <div class="card-value" style="font-size: 15px;" data-testid="run-status">Ready</div>
      </div>
    </div>

    <!-- 5-Step Guided Wizard Bar -->
    <div class="stepper">
      <button class="step-tab active" data-testid="step-tab-1" onclick="goToStep(1)">
        <span class="step-num">Step 1</span>
        <span class="step-title">Scan &amp; Preview</span>
      </button>
      <button class="step-tab" data-testid="step-tab-2" onclick="goToStep(2)">
        <span class="step-num">Step 2</span>
        <span class="step-title">Archive Backup</span>
      </button>
      <button class="step-tab" data-testid="step-tab-3" onclick="goToStep(3)">
        <span class="step-num">Step 3</span>
        <span class="step-title">Dry-Run Test</span>
      </button>
      <button class="step-tab" data-testid="step-tab-4" onclick="goToStep(4)">
        <span class="step-num">Step 4</span>
        <span class="step-title">Live Safe Purge</span>
      </button>
      <button class="step-tab" data-testid="step-tab-5" onclick="goToStep(5)">
        <span class="step-num">Step 5</span>
        <span class="step-title">Certify &amp; Restore</span>
      </button>
    </div>

    <!-- STEP 1: SCAN -->
    <section class="wizard-card" data-testid="wizard-step-1">
      <div class="wizard-head">
        <div>
          <h2>Step 1 — Scan Catalog &amp; Preview Impact</h2>
          <p class="wizard-desc">100% read-only check. Finds connected child tables, safe deletion order, missing indexes, and exact row counts.</p>
        </div>
        <button class="btn-scan" data-testid="btn-scan" onclick="runScan()">Run Safety Scan</button>
      </div>
      <div data-testid="scan-section" style="display:none;">
        <div class="dag-flow" data-testid="dag-flow"></div>
        <table>
          <thead><tr><th>Table</th><th>Est. Rows</th><th>Size (MB)</th><th>Candidate Purge Rows</th></tr></thead>
          <tbody data-testid="scan-table-body"></tbody>
        </table>
        <div data-testid="scan-warnings"></div>
      </div>
      <div class="wizard-footer">
        <span style="font-size:12.5px; color:var(--muted);">Need to change table or cutoff? Click <strong>⚙ Configure Rules</strong> above.</span>
        <button class="btn-ghost" data-testid="btn-next-1" onclick="goToStep(2)">Next: Archive Backup →</button>
      </div>
    </section>

    <!-- STEP 2: ARCHIVE -->
    <section class="wizard-card" data-testid="wizard-step-2" style="display:none;">
      <div class="wizard-head">
        <div>
          <h2>Step 2 — Archive Old Rows to Parquet Backup</h2>
          <p class="wizard-desc">Saves all matching rows into compressed Parquet files (~85% smaller) with SHA-256 checksums before anything is deleted.</p>
        </div>
        <button class="btn-archive" data-testid="btn-archive" onclick="runArchive()">Create Parquet Archive</button>
      </div>
      <div data-testid="archive-section" style="display:none;">
        <table>
          <thead><tr><th>Table</th><th>Rows</th><th>Compression</th><th>File</th><th>SHA-256 Checksum</th></tr></thead>
          <tbody data-testid="archive-table-body"></tbody>
        </table>
      </div>
      <div class="wizard-footer">
        <button class="btn-ghost" onclick="goToStep(1)">← Back: Scan</button>
        <button class="btn-ghost" data-testid="btn-next-2" onclick="goToStep(3)">Next: Dry-Run Test →</button>
      </div>
    </section>

    <!-- STEP 3: DRY-RUN -->
    <section class="wizard-card" data-testid="wizard-step-3" style="display:none;">
      <div class="wizard-head">
        <div>
          <h2>Step 3 — Simulate Purge (Dry-Run)</h2>
          <p class="wizard-desc">Simulates the cascade deletion pipeline and verifies exact row counts without modifying or deleting any database rows.</p>
        </div>
        <button class="btn-dry" data-testid="btn-dry-run" onclick="runPurge(true)">Run Dry-Run Simulation</button>
      </div>
      <div data-testid="dryrun-section" style="display:none;">
        <div class="ok-box" data-testid="dryrun-summary"></div>
        <table style="margin-top: 12px;">
          <thead><tr><th>Table</th><th>Status</th><th>Simulated Rows</th><th>Duration</th></tr></thead>
          <tbody data-testid="dryrun-table-body"></tbody>
        </table>
      </div>
      <div class="wizard-footer">
        <button class="btn-ghost" onclick="goToStep(2)">← Back: Archive</button>
        <button class="btn-ghost" data-testid="btn-next-3" onclick="goToStep(4)">Next: Live Safe Purge →</button>
      </div>
    </section>

    <!-- STEP 4: LIVE PURGE -->
    <section class="wizard-card" data-testid="wizard-step-4" style="display:none;">
      <div class="wizard-head">
        <div>
          <h2>Step 4 — Execute Live Zero-Lock Purge</h2>
          <p class="wizard-desc">Deletes in 2,000-row micro-batches while monitoring transaction log space. If you skipped Step 2, ProofPurge auto-archives to Parquet first.</p>
        </div>
        <button class="btn-live" data-testid="btn-live-purge" onclick="runPurge(false)">Execute Live Purge</button>
      </div>
      <div data-testid="purge-section" style="display:none;">
        <div class="ok-box" data-testid="purge-summary"></div>
        <table style="margin-top: 12px;">
          <thead><tr><th>Table</th><th>Status</th><th>Rows Purged</th><th>Duration</th></tr></thead>
          <tbody data-testid="purge-table-body"></tbody>
        </table>
      </div>
      <div class="wizard-footer">
        <button class="btn-ghost" onclick="goToStep(3)">← Back: Dry-Run</button>
        <button class="btn-ghost" data-testid="btn-next-4" onclick="goToStep(5)">Next: Certify &amp; Restore →</button>
      </div>
    </section>

    <!-- STEP 5: CERTIFY & RESTORE -->
    <section class="wizard-card" data-testid="wizard-step-5" style="display:none;">
      <div class="wizard-head">
        <div>
          <h2>Step 5 — Compliance Certificate &amp; 1-Click Restore</h2>
          <p class="wizard-desc">Issue a tamper-proof GDPR/DPDP PDF certificate, verify file integrity, or restore only deleted rows back from Parquet.</p>
        </div>
        <div style="display:flex; gap:8px; flex-wrap:wrap;">
          <button class="btn-certify" data-testid="btn-certify" onclick="runCertify()">Issue Certificate</button>
          <button class="btn-verify" data-testid="btn-verify" onclick="runVerify()" disabled>Verify Authenticity</button>
          <button class="btn-restore" data-testid="btn-restore-all" onclick="restoreAllDeleted()">↻ Restore All Deleted Data</button>
        </div>
      </div>

      <div data-testid="cert-section" style="display:none; margin-bottom:16px;">
        <div style="display:flex; justify-content:space-between; align-items:center; margin-bottom:8px;">
          <strong style="color:var(--accent);">Signed Compliance Certificate</strong>
          <a class="btn-link btn-ghost btn-sm" data-testid="btn-download-pdf" href="#" target="_blank" style="display:none;">Download PDF Certificate</a>
        </div>
        <div class="card" style="background: #0f172a;">
          <div><strong>Certificate ID:</strong> <span data-testid="cert-id">—</span></div>
          <div><strong>Issued UTC:</strong> <span data-testid="cert-issued">—</span></div>
          <div><strong>Rows Archived / Purged:</strong> <span data-testid="cert-counts">—</span></div>
          <div><strong>Payload SHA-256:</strong> <span class="mono" data-testid="cert-hash">—</span></div>
          <div><strong>HMAC-SHA256 Signature:</strong> <span class="mono" data-testid="cert-sig">—</span></div>
          <div><strong>PDF Report:</strong> <span class="mono" data-testid="cert-pdf">—</span></div>
        </div>
        <div data-testid="verify-result"></div>
      </div>

      <div data-testid="restore-section">
        <div style="display:flex; justify-content:space-between; align-items:center; margin-bottom:8px;">
          <strong style="color:var(--accent);">Parquet Snapshots (1-Click Per-Table Restore)</strong>
          <button class="btn-ghost btn-sm" data-testid="btn-refresh-archives" onclick="loadArchives()">Refresh</button>
        </div>
        <table>
          <thead><tr><th>Restore Order &amp; Hierarchy</th><th>Table</th><th>Archive File</th><th>Size</th><th>Created (UTC)</th><th>Action</th></tr></thead>
          <tbody data-testid="restore-table-body">
            <tr><td colspan="6" style="color:var(--muted);">No Parquet archives yet.</td></tr>
          </tbody>
        </table>
        <div data-testid="restore-result"></div>
      </div>

      <div class="wizard-footer">
        <button class="btn-ghost" onclick="goToStep(4)">← Back: Live Purge</button>
        <button class="btn-ghost" onclick="goToStep(1)">↻ Start New Cycle</button>
      </div>
    </section>
  </main>

  <!-- MODAL 1: HELP & HOW-TO GUIDE -->
  <div class="modal-backdrop" id="help-modal" data-testid="help-modal" onclick="if(event.target===this) closeModal('help-modal')">
    <div class="modal">
      <div class="modal-head">
        <h2>How to Use ProofPurge (Quick Guide)</h2>
        <button class="btn-ghost btn-sm" data-testid="btn-close-help" onclick="closeModal('help-modal')">✕ Close</button>
      </div>
      <div class="help-item"><strong>1. Configure Rules &amp; Policies</strong>Click <em>⚙ Configure Rules</em> to pick your database, Root Table, and Date Column from dropdowns. Click <em>📋 All Policies</em> to manage multiple retention rules.</div>
      <div class="help-item"><strong>2. Scan &amp; Preview (Read-Only)</strong>Step 1 inspects foreign keys, warns about missing indexes, and counts how many rows match your rule — without changing anything.</div>
      <div class="help-item"><strong>3. Archive Before Deleting (Safety Net)</strong>Step 2 copies old rows into compressed Parquet files (~85% smaller) with SHA-256 hashes. If you skip Step 2, Step 4 automatically archives first!</div>
      <div class="help-item"><strong>4. Zero-Lock Micro-Batch Purge</strong>Step 4 deletes 2,000 rows at a time while watching transaction log usage so your live application stays fast and unblocked.</div>
      <div class="help-item"><strong>5. Certify &amp; 1-Click Restore</strong>Step 5 generates a signed GDPR/DPDP compliance PDF. Need data back? Click <em>↻ Restore All Deleted Data</em> to restore only missing rows in Parent → Child order.</div>
    </div>
  </div>

  <!-- MODAL 2: ALL POLICIES MANAGER -->
  <div class="modal-backdrop" id="policies-modal" data-testid="policies-modal" onclick="if(event.target===this) closeModal('policies-modal')">
    <div class="modal">
      <div class="modal-head">
        <h2>All Retention Policies</h2>
        <div style="display:flex; gap:8px;">
          <button class="btn-scan btn-sm" data-testid="btn-add-policy" onclick="addPolicy()">+ New Policy</button>
          <button class="btn-ghost btn-sm" data-testid="btn-close-policies" onclick="closeModal('policies-modal')">✕ Close</button>
        </div>
      </div>
      <table>
        <thead><tr><th>Policy Name</th><th>Root Table</th><th>Date Column</th><th>Cutoff</th><th>Filter</th><th>Actions</th></tr></thead>
        <tbody data-testid="policies-table-body"></tbody>
      </table>
    </div>
  </div>

  <!-- MODAL 3: CONFIGURE RULES (CASCADING DROPDOWNS) -->
  <div class="modal-backdrop" id="setup-modal" data-testid="setup-section" onclick="if(event.target===this) closeModal('setup-modal')">
    <div class="modal">
      <div class="modal-head">
        <h2>Configure Retention Rules</h2>
        <button class="btn-ghost btn-sm" data-testid="btn-close-setup" onclick="closeModal('setup-modal')">✕ Close</button>
      </div>
      <div class="form-grid">
        <div class="field">
          <label for="cfg-driver">Database Engine</label>
          <select id="cfg-driver" data-testid="cfg-driver">
            <option value="sqlserver">SQL Server</option>
            <option value="postgres">PostgreSQL</option>
          </select>
        </div>
        <div class="field" style="grid-column: span 2;">
          <label for="cfg-conn">Connection String</label>
          <input id="cfg-conn" data-testid="cfg-conn" type="text" />
        </div>
        <div class="field">
          <label for="cfg-policy">Policy Name</label>
          <input id="cfg-policy" data-testid="cfg-policy" type="text" />
        </div>
        <div class="field">
          <label for="cfg-root">Root Table (Auto-Loaded)</label>
          <select id="cfg-root" data-testid="cfg-root" onchange="onRootTableChanged()"></select>
        </div>
        <div class="field">
          <label for="cfg-datecol">Date / Timestamp Column (Cascading)</label>
          <select id="cfg-datecol" data-testid="cfg-datecol"></select>
        </div>
        <div class="field">
          <label for="cfg-cutoff">Retention Cutoff (e.g. 30d, 12m, 3y)</label>
          <input id="cfg-cutoff" data-testid="cfg-cutoff" type="text" />
        </div>
        <div class="field">
          <label for="cfg-where">Optional SQL Filter (WHERE)</label>
          <input id="cfg-where" data-testid="cfg-where" type="text" placeholder="e.g. Status = 'CLOSED'" />
        </div>
        <div class="field">
          <label for="cfg-batch">Micro-Batch Size</label>
          <input id="cfg-batch" data-testid="cfg-batch" type="number" min="100" max="50000" />
        </div>
        <div class="field">
          <label for="cfg-logpct">Max Log Space Threshold (%)</label>
          <input id="cfg-logpct" data-testid="cfg-logpct" type="number" min="10" max="95" step="0.5" />
        </div>
      </div>
      <div style="margin-top:12px; font-size:12.5px; color:var(--muted);" data-testid="cfg-cascade-preview"></div>
      <div style="margin-top:16px; display:flex; align-items:center; gap:10px;">
        <button class="btn-ghost btn-sm" data-testid="btn-load-schema" onclick="loadSchema()">↻ Load Tables from DB</button>
        <button class="btn-scan" data-testid="btn-save-config" onclick="saveConfig()">Save Rules</button>
        <span data-testid="config-save-msg" style="font-size:13px; color:#86efac;"></span>
      </div>
    </div>
  </div>

  <!-- MODAL 4: BLOB & FILE STORAGE LIFECYCLE -->
  <div class="modal-backdrop" id="blobs-modal" data-testid="blobs-modal" onclick="if(event.target===this) closeModal('blobs-modal')">
    <div class="modal">
      <div class="modal-head">
        <h2>Blob &amp; File Storage Purging (PDF, Images, Videos, Traces)</h2>
        <button class="btn-ghost btn-sm" data-testid="btn-close-blobs" onclick="closeModal('blobs-modal')">✕ Close</button>
      </div>
      <div class="form-grid">
        <div class="field">
          <label for="blob-name">Rule Name</label>
          <input id="blob-name" data-testid="blob-name" type="text" value="media_and_traces" />
        </div>
        <div class="field">
          <label for="blob-provider">Storage Provider</label>
          <select id="blob-provider" data-testid="blob-provider" onchange="toggleBlobProviderFields()">
            <option value="local">Local / NAS Folder</option>
            <option value="azure">Azure Blob Storage</option>
          </select>
        </div>
        <div class="field" id="blob-dir-wrap">
          <label for="blob-dir">Source Folder Path</label>
          <input id="blob-dir" data-testid="blob-dir" type="text" value="./blob-demo" />
        </div>
        <div class="field" id="blob-container-wrap" style="display:none;">
          <label for="blob-container">Azure Container</label>
          <input id="blob-container" data-testid="blob-container" type="text" placeholder="e.g. invoices" />
        </div>
        <div class="field" id="blob-prefix-wrap" style="display:none;">
          <label for="blob-prefix">Virtual Folder Prefix</label>
          <input id="blob-prefix" data-testid="blob-prefix" type="text" placeholder="e.g. 2024/pdfs" />
        </div>
        <div class="field" style="grid-column: span 2;">
          <label for="blob-ext">File Extensions (comma-separated)</label>
          <input id="blob-ext" data-testid="blob-ext" type="text" value=".pdf, .png, .jpg, .mp4, .trace, .log" />
        </div>
        <div class="field">
          <label for="blob-cutoff">Age Cutoff (e.g. 90d, 1y)</label>
          <input id="blob-cutoff" data-testid="blob-cutoff" type="text" value="90d" />
        </div>
      </div>
      <div style="margin-top:14px; display:flex; gap:8px; flex-wrap:wrap;">
        <button class="btn-ghost btn-sm" data-testid="btn-blob-save" onclick="runBlobAction('save')">Save Rule</button>
        <button class="btn-scan btn-sm" data-testid="btn-blob-scan" onclick="runBlobAction('scan')">1. Scan Files</button>
        <button class="btn-archive btn-sm" data-testid="btn-blob-archive" onclick="runBlobAction('archive')">2. Archive ZIP</button>
        <button class="btn-dry btn-sm" data-testid="btn-blob-dry" onclick="runBlobAction('dry-run')">3. Dry-Run</button>
        <button class="btn-live btn-sm" data-testid="btn-blob-purge" onclick="runBlobAction('purge')">4. Live Purge</button>
        <button class="btn-restore btn-sm" data-testid="btn-blob-restore" onclick="runBlobAction('restore')">↻ Restore Files</button>
      </div>
      <div data-testid="blob-result" style="margin-top:14px;"></div>
    </div>
  </div>

  <script>
    let currentStep = 1;
    let latestCertJsonPath = null;
    let schemaCache = { tables: [], columnsByTable: {}, foreignKeys: [] };
    let statusCache = null;

    function goToStep(step) {
      currentStep = step;
      for (let i = 1; i <= 5; i++) {
        document.querySelector(`[data-testid="wizard-step-${i}"]`).style.display = (i === step) ? 'block' : 'none';
        const tab = document.querySelector(`[data-testid="step-tab-${i}"]`);
        tab.classList.toggle('active', i === step);
      }
      if (step === 5) loadArchives();
    }

    function markStepDone(step) {
      document.querySelector(`[data-testid="step-tab-${step}"]`).classList.add('done');
    }

    function openModal(id) { document.getElementById(id).classList.add('open'); }
    function closeModal(id) { document.getElementById(id).classList.remove('open'); }

    function toggleBlobProviderFields() {
      const p = document.getElementById('blob-provider').value;
      const isAzure = p === 'azure';
      document.getElementById('blob-dir-wrap').style.display = isAzure ? 'none' : 'block';
      document.getElementById('blob-container-wrap').style.display = isAzure ? 'block' : 'none';
      document.getElementById('blob-prefix-wrap').style.display = isAzure ? 'block' : 'none';
    }

    async function openBlobsModal() {
      const res = await fetch('/api/blobs');
      const b = await res.json();
      document.getElementById('blob-name').value = b.name || 'media_and_traces';
      document.getElementById('blob-provider').value = b.provider || 'local';
      document.getElementById('blob-dir').value = b.sourceDirectory || './blob-demo';
      document.getElementById('blob-container').value = b.container || '';
      document.getElementById('blob-prefix').value = b.prefix || '';
      document.getElementById('blob-ext').value = b.extensions || '.pdf, .png, .jpg, .mp4, .trace, .log';
      document.getElementById('blob-cutoff').value = b.retentionCutoff || '90d';
      toggleBlobProviderFields();
      openModal('blobs-modal');
    }

    async function runBlobAction(action) {
      const payload = {
        name: document.getElementById('blob-name').value,
        provider: document.getElementById('blob-provider').value,
        sourceDirectory: document.getElementById('blob-dir').value,
        container: document.getElementById('blob-container').value,
        prefix: document.getElementById('blob-prefix').value,
        extensions: document.getElementById('blob-ext').value,
        retentionCutoff: document.getElementById('blob-cutoff').value
      };
      const res = await fetch(`/api/blobs/${action}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload)
      });
      const d = await res.json();
      const box = document.querySelector('[data-testid="blob-result"]');
      if (!res.ok) {
        box.innerHTML = `<div class="warn-box">✗ ${d.error || 'Operation failed'}</div>`;
        return;
      }
      if (action === 'save') {
        box.innerHTML = `<div class="ok-box">✓ ${d.message}</div>`;
      } else if (action === 'scan') {
        const extSummary = Object.entries(d.countByExtension || {}).map(([k, v]) => `${k}: ${v}`).join(' · ') || 'None';
        box.innerHTML = `<div class="ok-box"><strong>Scan:</strong> ${d.fileCount.toLocaleString()} files (${(d.totalSizeBytes / 1048576).toFixed(2)} MB) matching cutoff.<br/><span style="color:var(--muted);">${extSummary}</span></div>`;
      } else if (action === 'archive') {
        box.innerHTML = `<div class="ok-box">✓ Archived ${d.fileCount.toLocaleString()} files to <span class="mono">${d.archiveZipPath}</span><br/>SHA-256: <span class="mono">${d.sha256Checksum}</span></div>`;
      } else if (action === 'dry-run' || action === 'purge') {
        const tag = d.isDryRun ? 'DRY-RUN' : (d.autoArchived ? '[Auto-Archived] LIVE PURGE' : 'LIVE PURGE');
        box.innerHTML = `<div class="ok-box">✓ <strong>${tag}:</strong> ${d.filesDeleted.toLocaleString()} files (${(d.bytesFreed / 1048576).toFixed(2)} MB) in ${d.duration ? '' : ''}${(d.filesDeleted >= 0 ? 'completed' : '')}.</div>`;
      } else if (action === 'restore') {
        box.innerHTML = `<div class="ok-box">✓ Restored <strong>${d.filesRestored.toLocaleString()}</strong> deleted files (skipped ${d.filesSkippedExisting.toLocaleString()} existing).</div>`;
      }
    }

    async function openSetupModal() {
      document.querySelector('[data-testid="config-save-msg"]').textContent = '';
      openModal('setup-modal');
      await loadConfig();
    }

    async function openPoliciesModal() {
      await loadStatus();
      renderPoliciesModal();
      openModal('policies-modal');
    }

    function renderPoliciesModal() {
      const policies = (statusCache && statusCache.policies) || [];
      const activeIdx = statusCache ? statusCache.activePolicyIndex : 0;
      document.querySelector('[data-testid="policies-table-body"]').innerHTML = policies.map(p =>
        `<tr>
          <td><strong>${p.name}</strong> ${p.index === activeIdx ? '<span class="status-pill">ACTIVE</span>' : ''}</td>
          <td>${p.rootTable}</td>
          <td>${p.dateColumn || '—'}</td>
          <td>${p.retentionCutoff}</td>
          <td class="mono">${p.whereClause || '—'}</td>
          <td style="display:flex; gap:6px;">
            <button class="btn-scan btn-sm" data-testid="btn-switch-policy-${p.index}" onclick="switchPolicyFromModal(${p.index})">Select</button>
            ${policies.length > 1 ? `<button class="btn-danger btn-sm" data-testid="btn-delete-policy-${p.index}" onclick="deletePolicy(${p.index})">Delete</button>` : ''}
          </td>
        </tr>`
      ).join('');
    }

    async function switchPolicyFromModal(idx) {
      await fetch('/api/policy/select', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ index: idx })
      });
      await loadStatus();
      renderPoliciesModal();
      closeModal('policies-modal');
    }

    async function selectPolicy() {
      const idx = parseInt(document.getElementById('policy-select').value, 10);
      await fetch('/api/policy/select', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ index: idx })
      });
      await loadStatus();
      await loadArchives();
    }

    async function addPolicy() {
      await fetch('/api/policy/add', { method: 'POST' });
      await loadStatus();
      renderPoliciesModal();
      closeModal('policies-modal');
      await openSetupModal();
    }

    async function deletePolicy(idx) {
      await fetch('/api/policy/delete', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ index: idx })
      });
      await loadStatus();
      renderPoliciesModal();
    }

    async function loadConfig() {
      const res = await fetch('/api/config');
      const c = await res.json();
      document.getElementById('cfg-driver').value = c.driver;
      document.getElementById('cfg-conn').value = c.connectionString;
      document.getElementById('cfg-policy').value = c.policyName;
      document.getElementById('cfg-cutoff').value = c.retentionCutoff;
      document.getElementById('cfg-where').value = c.whereClause || '';
      document.getElementById('cfg-batch').value = c.maxBatchSize;
      document.getElementById('cfg-logpct').value = c.maxLogPercent;
      await loadSchema(c.rootTable, c.dateColumn);
    }

    async function loadSchema(preferredTable = null, preferredColumn = null) {
      const driver = document.getElementById('cfg-driver').value;
      const connectionString = document.getElementById('cfg-conn').value;
      const rootSel = document.getElementById('cfg-root');
      const colSel = document.getElementById('cfg-datecol');
      const currentRoot = preferredTable || rootSel.value;
      const currentCol = preferredColumn || colSel.value;

      try {
        const res = await fetch('/api/schema', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ driver, connectionString })
        });
        if (!res.ok) throw new Error('Schema fetch failed');
        schemaCache = await res.json();

        rootSel.innerHTML = schemaCache.tables.map(t => `<option value="${t}">${t}</option>`).join('');
        if (currentRoot && schemaCache.tables.includes(currentRoot)) {
          rootSel.value = currentRoot;
        }
        onRootTableChanged(currentCol);
      } catch {
        if (currentRoot) rootSel.innerHTML = `<option value="${currentRoot}">${currentRoot}</option>`;
        if (currentCol) colSel.innerHTML = `<option value="${currentCol}">${currentCol}</option>`;
      }
    }

    function onRootTableChanged(preferredColumn = null) {
      const rootTable = document.getElementById('cfg-root').value;
      const colSel = document.getElementById('cfg-datecol');
      const cols = schemaCache.columnsByTable[rootTable] || [];

      const sorted = [...cols].sort((a, b) => (b.isDateType ? 1 : 0) - (a.isDateType ? 1 : 0));
      colSel.innerHTML = sorted.map(c =>
        `<option value="${c.columnName}">${c.columnName} (${c.dataType})${c.isDateType ? ' ★ Date' : ''}</option>`
      ).join('');

      if (preferredColumn && cols.some(c => c.columnName === preferredColumn)) {
        colSel.value = preferredColumn;
      } else {
        const firstDate = sorted.find(c => c.isDateType);
        if (firstDate) colSel.value = firstDate.columnName;
      }

      const visited = new Set([rootTable]);
      const links = [];
      function walk(parent) {
        for (const fk of schemaCache.foreignKeys) {
          if (fk.parentTable.toLowerCase() === parent.toLowerCase() && !visited.has(fk.childTable)) {
            visited.add(fk.childTable);
            links.push(`${fk.childTable} (${fk.childColumn} → ${fk.parentTable})`);
            walk(fk.childTable);
          }
        }
      }
      walk(rootTable);
      document.querySelector('[data-testid="cfg-cascade-preview"]').innerHTML = links.length > 0
        ? `<strong>Auto-Discovered Cascade Children:</strong> ${links.join(' · ')}`
        : `<strong>Auto-Discovered Cascade Children:</strong> None (standalone table)`;
    }

    async function saveConfig() {
      const payload = {
        driver: document.getElementById('cfg-driver').value,
        connectionString: document.getElementById('cfg-conn').value,
        policyName: document.getElementById('cfg-policy').value,
        rootTable: document.getElementById('cfg-root').value,
        dateColumn: document.getElementById('cfg-datecol').value,
        retentionCutoff: document.getElementById('cfg-cutoff').value,
        whereClause: document.getElementById('cfg-where').value,
        maxBatchSize: parseInt(document.getElementById('cfg-batch').value, 10),
        maxLogPercent: parseFloat(document.getElementById('cfg-logpct').value)
      };
      const res = await fetch('/api/config', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload)
      });
      const data = await res.json();
      document.querySelector('[data-testid="config-save-msg"]').textContent = data.message || 'Saved!';
      await loadStatus();
    }

    async function loadStatus() {
      const res = await fetch('/api/status');
      const data = await res.json();
      statusCache = data;
      document.querySelector('[data-testid="driver-badge"]').textContent = data.driver.toUpperCase();
      document.querySelector('[data-testid="license-badge"]').textContent = data.license?.isLicensed ? `${data.license.plan.toUpperCase()} (${data.license.organization})` : 'Community';
      document.querySelector('[data-testid="policy-name"]').textContent = data.policyName;
      document.querySelector('[data-testid="policy-count"]').textContent = String((data.policies || []).length);

      const sel = document.getElementById('policy-select');
      if (data.policies) {
        sel.innerHTML = data.policies.map(p => `<option value="${p.index}">${p.name} (${p.rootTable})</option>`).join('');
        sel.value = String(data.activePolicyIndex ?? 0);
      }
      document.querySelector('[data-testid="policy-rule"]').textContent = `${data.rootTable} (${data.dateColumn} < ${data.retentionCutoff})`;
      document.querySelector('[data-testid="log-usage"]').textContent = `${data.vitals.usedLogSpacePercent.toFixed(2)}%`;
    }

    function setBusy(label) {
      document.querySelector('[data-testid="run-status"]').textContent = label;
    }

    async function runScan() {
      setBusy('Scanning catalog...');
      const res = await fetch('/api/scan', { method: 'POST' });
      const data = await res.json();
      document.querySelector('[data-testid="scan-section"]').style.display = 'block';

      document.querySelector('[data-testid="dag-flow"]').innerHTML = data.deletionOrder.map((t, idx) => {
        const isLast = idx === data.deletionOrder.length - 1;
        const node = `<span class="dag-node ${isLast ? 'root' : ''}">${idx + 1}. ${t}${isLast ? ' (Root)' : ''}</span>`;
        return isLast ? node : node + '<span class="dag-arrow">→</span>';
      }).join('');

      document.querySelector('[data-testid="scan-table-body"]').innerHTML = data.tables.map(t =>
        `<tr><td><strong>${t.name}</strong></td><td>${t.estimatedRows.toLocaleString()}</td><td>${t.sizeMb.toFixed(2)}</td><td><strong>${t.candidateRows.toLocaleString()}</strong></td></tr>`
      ).join('');

      document.querySelector('[data-testid="scan-warnings"]').innerHTML =
        (data.warnings || []).map(w => `<div class="warn-box">⚠ ${w}</div>`).join('');
      markStepDone(1);
      setBusy('Scan Complete');
    }

    async function runArchive() {
      setBusy('Archiving to Parquet...');
      const res = await fetch('/api/archive', { method: 'POST' });
      const data = await res.json();
      document.querySelector('[data-testid="archive-section"]').style.display = 'block';
      document.querySelector('[data-testid="archive-table-body"]').innerHTML = data.archives.map(a =>
        `<tr><td><strong>${a.tableName}</strong></td><td>${a.rowCount.toLocaleString()}</td><td>${a.compressionRatio.toFixed(1)}%</td><td class="mono">${a.fileName}</td><td class="mono">${a.sha256Checksum}</td></tr>`
      ).join('');
      await loadArchives();
      markStepDone(2);
      setBusy('Archive Complete');
    }

    let purgePollTimer = null;

    async function runPurge(dryRun) {
      setBusy(dryRun ? 'Starting Dry-Run...' : 'Starting Background Purge...');
      const res = await fetch(dryRun ? '/api/purge/dry-run' : '/api/purge/live', { method: 'POST' });
      if (res.status === 409) {
        startPurgePolling();
        return;
      }
      await pollPurgeJob();
      startPurgePolling();
    }

    function startPurgePolling() {
      if (purgePollTimer) clearInterval(purgePollTimer);
      purgePollTimer = setInterval(pollPurgeJob, 350);
    }

    async function pollPurgeJob() {
      const res = await fetch('/api/purge/job');
      const data = await res.json();
      if (!data || data.status === 'IDLE') return;

      if (data.status === 'RUNNING') {
        setBusy(data.phaseLabel || 'Running in background...');
        if (data.logSpacePercent > 0) {
          document.querySelector('[data-testid="log-usage"]').textContent = `${data.logSpacePercent.toFixed(2)}%`;
        }
        return;
      }

      if (purgePollTimer) {
        clearInterval(purgePollTimer);
        purgePollTimer = null;
      }

      const prefix = data.autoArchived ? '[Auto-archived to Parquet first for safety] ' : '';
      if (data.isDryRun) {
        document.querySelector('[data-testid="dryrun-section"]').style.display = 'block';
        document.querySelector('[data-testid="dryrun-summary"]').textContent =
          `DRY-RUN completed: ${data.totalRowsPurged.toLocaleString()} rows in ${data.totalDurationSeconds.toFixed(2)}s`;
        document.querySelector('[data-testid="dryrun-table-body"]').innerHTML = (data.tables || []).map(t =>
          `<tr><td><strong>${t.tableName}</strong></td><td><span class="status-pill">${t.status}</span></td><td>${t.rowsPurged.toLocaleString()}</td><td>${t.durationSeconds.toFixed(2)}s</td></tr>`
        ).join('');
        markStepDone(3);
        setBusy('Dry-Run Complete');
      } else {
        document.querySelector('[data-testid="purge-section"]').style.display = 'block';
        document.querySelector('[data-testid="purge-summary"]').textContent = data.completedSuccessfully
          ? `${prefix}LIVE PURGE completed: ${data.totalRowsPurged.toLocaleString()} rows in ${data.totalDurationSeconds.toFixed(2)}s`
          : `LIVE PURGE failed: ${data.errorMessage || 'Unknown error'}`;
        document.querySelector('[data-testid="purge-table-body"]').innerHTML = (data.tables || []).map(t =>
          `<tr><td><strong>${t.tableName}</strong></td><td><span class="status-pill">${t.status}</span></td><td>${t.rowsPurged.toLocaleString()}</td><td>${t.durationSeconds.toFixed(2)}s</td></tr>`
        ).join('');
        await loadArchives();
        if (data.completedSuccessfully) markStepDone(4);
        setBusy(data.completedSuccessfully ? 'Live Purge Complete' : 'Live Purge Failed');
      }
      await loadStatus();
    }

    async function loadArchives() {
      const res = await fetch('/api/archives');
      const data = await res.json();
      const tbody = document.querySelector('[data-testid="restore-table-body"]');
      if (!data.archives || data.archives.length === 0) {
        tbody.innerHTML = '<tr><td colspan="6" style="color:var(--muted);">No Parquet archives found yet. Complete Step 2 first.</td></tr>';
        return;
      }

      const seen = new Set();
      const latest = data.archives.filter(a => {
        if (seen.has(a.tableName)) return false;
        seen.add(a.tableName);
        return true;
      });

      tbody.innerHTML = latest.map(a =>
        `<tr>
          <td><span class="badge" style="${a.isRoot ? 'background:rgba(251,113,133,0.18);color:#fda4af;border-color:rgba(251,113,133,0.4);' : ''}">${a.restoreStep} · ${a.hierarchyLabel}</span></td>
          <td><strong>${a.tableName}</strong></td>
          <td class="mono">${a.fileName}</td>
          <td>${a.sizeKb.toFixed(1)} KB</td>
          <td>${a.createdUtc}</td>
          <td><button class="btn-restore btn-sm" data-testid="btn-restore-${a.tableName}" onclick='restoreArchive(${JSON.stringify(a.fullPath)}, ${JSON.stringify(a.tableName)})'>Restore to DB</button></td>
        </tr>`
      ).join('');
    }

    async function restoreAllDeleted() {
      setBusy('Restoring deleted rows (Parent → Child)...');
      const res = await fetch('/api/restore-all', { method: 'POST' });
      const data = await res.json();
      const el = document.querySelector('[data-testid="restore-result"]');
      if (!res.ok) {
        el.innerHTML = `<div class="warn-box" data-testid="restore-status-box">✗ Restore failed: ${data.error}</div>`;
        setBusy('Restore Failed');
        return;
      }
      const details = (data.tables || []).map(t => `${t.tableName}: +${t.restoredCount.toLocaleString()}`).join(' · ');
      el.innerHTML = `<div class="ok-box" data-testid="restore-status-box">✓ Restored <strong>${data.totalRestored.toLocaleString()}</strong> deleted rows in Parent → Child order (${details}).</div>`;
      setBusy('Restore Complete');
    }

    async function restoreArchive(filePath, tableName) {
      setBusy(`Restoring ${tableName}...`);
      const res = await fetch('/api/restore', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ filePath, tableName, schema: 'dbo' })
      });
      const data = await res.json();
      const el = document.querySelector('[data-testid="restore-result"]');
      if (!res.ok) {
        el.innerHTML = `<div class="warn-box" data-testid="restore-status-box">✗ Restore failed: ${data.error}</div>`;
        setBusy('Restore Failed');
        return;
      }
      if (data.restoredCount === 0) {
        el.innerHTML = `<div class="ok-box" data-testid="restore-status-box">✓ All records from <span class="mono">${data.fileName}</span> are already present in <strong>${data.schema}.${data.tableName}</strong> (0 duplicates inserted).</div>`;
      } else {
        el.innerHTML = `<div class="ok-box" data-testid="restore-status-box">✓ Restored <strong>${data.restoredCount.toLocaleString()}</strong> rows into <strong>${data.schema}.${data.tableName}</strong> from <span class="mono">${data.fileName}</span> (original IDs preserved).</div>`;
      }
      setBusy('Restore Complete');
    }

    async function runCertify() {
      setBusy('Issuing Certificate...');
      const res = await fetch('/api/certify', { method: 'POST' });
      const data = await res.json();
      latestCertJsonPath = data.jsonPath;
      document.querySelector('[data-testid="cert-section"]').style.display = 'block';
      document.querySelector('[data-testid="cert-id"]').textContent = data.certificateId;
      document.querySelector('[data-testid="cert-issued"]').textContent = data.issuedAtUtc;
      document.querySelector('[data-testid="cert-counts"]').textContent = `${data.totalRowsArchived.toLocaleString()} archived / ${data.totalRowsPurged.toLocaleString()} purged`;
      document.querySelector('[data-testid="cert-hash"]').textContent = data.payloadSha256Hash;
      document.querySelector('[data-testid="cert-sig"]').textContent = data.digitalSignature;
      document.querySelector('[data-testid="cert-pdf"]').textContent = data.pdfPath;

      const dl = document.querySelector('[data-testid="btn-download-pdf"]');
      dl.href = `/api/certificates/download?file=${encodeURIComponent(data.pdfFileName)}`;
      dl.style.display = 'inline-flex';

      document.querySelector('[data-testid="btn-verify"]').disabled = false;
      markStepDone(5);
      setBusy('Certificate Issued');
    }

    async function runVerify() {
      setBusy('Verifying Signature & Archives...');
      const res = await fetch('/api/verify', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ jsonPath: latestCertJsonPath })
      });
      const data = await res.json();
      document.querySelector('[data-testid="verify-result"]').innerHTML =
        `<div class="${data.isValid ? 'ok-box' : 'warn-box'}" data-testid="verify-status-box">` +
        `<strong>${data.isValid ? '✓ AUTHENTIC & INTACT' : '✗ VERIFICATION FAILED'}</strong> — ${data.message} ` +
        `(${data.verifiedFileCount}/${data.totalFiles} archive files verified)</div>`;
      setBusy(data.isValid ? 'Verified Authentic' : 'Verification Failed');
    }

    loadStatus();
    pollPurgeJob().then(() => {
      fetch('/api/purge/job').then(r => r.json()).then(j => {
        if (j && j.status === 'RUNNING') startPurgePolling();
      });
    });
  </script>
</body>
</html>
""";
}
