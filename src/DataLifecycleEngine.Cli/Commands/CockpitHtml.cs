namespace DataLifecycleEngine.Cli.Commands;

internal static class CockpitHtml
{
    public const string Html = """
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>ProofPurge Cockpit — Enterprise Data Lifecycle &amp; Safe Purge</title>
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
      padding: 16px 28px;
      display: flex;
      justify-content: space-between;
      align-items: center;
      flex-wrap: wrap;
      gap: 12px;
    }
    .brand { display: flex; align-items: center; gap: 12px; }
    .brand h1 { margin: 0; font-size: 20px; letter-spacing: 0.3px; }
    .badge {
      font-size: 12px;
      padding: 3px 10px;
      border-radius: 999px;
      background: rgba(56, 189, 248, 0.15);
      color: var(--accent);
      border: 1px solid rgba(56, 189, 248, 0.35);
      font-weight: 600;
    }
    .container { max-width: 1200px; margin: 24px auto; padding: 0 20px; }
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 14px; margin-bottom: 18px; }
    .card {
      background: var(--panel);
      border: 1px solid var(--panel-border);
      border-radius: 10px;
      padding: 16px;
    }
    .card-label { font-size: 12px; color: var(--muted); text-transform: uppercase; letter-spacing: 0.6px; }
    .card-value { font-size: 22px; font-weight: 700; margin-top: 4px; }
    .guide-box {
      background: linear-gradient(135deg, rgba(56,189,248,0.08), rgba(168,85,247,0.08));
      border: 1px solid rgba(56,189,248,0.28);
      border-radius: 10px;
      padding: 16px 18px;
      margin-bottom: 18px;
    }
    .guide-header { display: flex; justify-content: space-between; align-items: center; gap: 10px; }
    .guide-steps {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(175px, 1fr));
      gap: 10px;
      margin-top: 12px;
    }
    .guide-step {
      background: rgba(15, 23, 42, 0.75);
      border: 1px solid var(--panel-border);
      border-radius: 8px;
      padding: 10px 12px;
      font-size: 12.5px;
    }
    .guide-step strong { color: var(--accent); display: block; margin-bottom: 2px; }
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: 10px;
      margin-bottom: 18px;
    }
    button, .btn-link {
      border: none;
      border-radius: 8px;
      padding: 10px 16px;
      font-size: 14px;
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
    button:disabled { opacity: 0.5; cursor: not-allowed; }
    .btn-sm { padding: 6px 12px; font-size: 12.5px; border-radius: 6px; }
    .btn-ghost { background: #1e293b; color: var(--text); border: 1px solid #334155; }
    .btn-scan { background: var(--accent); }
    .btn-archive { background: #34d399; }
    .btn-dry { background: var(--amber); }
    .btn-live { background: #fb7185; }
    .btn-certify { background: #c084fc; }
    .btn-verify { background: var(--green); }
    .btn-restore { background: #60a5fa; }
    .section {
      background: var(--panel);
      border: 1px solid var(--panel-border);
      border-radius: 10px;
      padding: 18px;
      margin-bottom: 18px;
    }
    .section-head { display: flex; justify-content: space-between; align-items: center; gap: 10px; margin-bottom: 12px; }
    .section h2 { margin: 0; font-size: 16px; color: var(--accent); }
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
  </style>
</head>
<body>
  <header>
    <div class="brand">
      <h1>ProofPurge Cockpit</h1>
      <span class="badge" data-testid="driver-badge">Loading...</span>
    </div>
    <div style="display:flex; align-items:center; gap:12px;">
      <span style="font-size: 13px; color: var(--muted);" data-testid="policy-subtitle">Loading policy...</span>
      <button class="btn-ghost btn-sm" data-testid="btn-toggle-setup" onclick="toggleSetup()">⚙ Configure Rules</button>
    </div>
  </header>

  <main class="container">
    <div class="guide-box" data-testid="user-guide-box">
      <div class="guide-header">
        <div>
          <strong style="font-size:15px;">How to Use ProofPurge (No CLI Required)</strong>
          <div style="font-size:12.5px; color:var(--muted);">Follow these steps to safely archive, purge, restore, or certify old database records with zero downtime.</div>
        </div>
        <button class="btn-ghost btn-sm" data-testid="btn-toggle-guide" onclick="toggleGuide()">Hide Guide</button>
      </div>
      <div class="guide-steps" id="guide-steps">
        <div class="guide-step"><strong>Step 1 · Configure</strong>Click <em>Configure Rules</em> to pick your DB, table, age cutoff (e.g. <code>3y</code>), and filter.</div>
        <div class="guide-step"><strong>Step 2 · Scan (Safe)</strong>Read-only check of foreign keys, missing indexes, and exact rows matching your rule.</div>
        <div class="guide-step"><strong>Step 3 · Archive</strong>Copies old rows into compressed Parquet files (~85% smaller) with SHA-256 hashes.</div>
        <div class="guide-step"><strong>Step 4 · Dry-Run &amp; Purge</strong>Simulate first, then delete in 2,000-row micro-batches while guarding log space.</div>
        <div class="guide-step"><strong>Step 5 · Restore / Certify</strong>Restore any Parquet backup in 1 click, or issue a signed PDF audit certificate.</div>
      </div>
    </div>

    <section class="section" data-testid="setup-section" style="display:none;">
      <div class="section-head">
        <h2>Retention Policy &amp; Database Setup</h2>
        <span style="font-size:12px; color:var(--muted);">Changes are saved directly to your YAML config</span>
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
      <div style="margin-top:10px; font-size:12.5px; color:var(--muted);" data-testid="cfg-cascade-preview"></div>
      <div style="margin-top:14px; display:flex; align-items:center; gap:12px;">
        <button class="btn-ghost btn-sm" data-testid="btn-load-schema" onclick="loadSchema()">↻ Load Tables from DB</button>
        <button class="btn-scan" data-testid="btn-save-config" onclick="saveConfig()">Save Rules</button>
        <span data-testid="config-save-msg" style="font-size:13px; color:#86efac;"></span>
      </div>
    </section>

    <div class="grid">
      <div class="card">
        <div class="card-label" style="display:flex; justify-content:space-between; align-items:center;">
          <span>Active Policy</span>
          <button class="btn-ghost btn-sm" style="padding:2px 8px; font-size:11px;" data-testid="btn-add-policy" onclick="addPolicy()">+ New Policy</button>
        </div>
        <div style="margin-top:6px;">
          <select id="policy-select" data-testid="policy-select" onchange="selectPolicy()" style="width:100%; padding:6px 8px; border-radius:6px; border:1px solid #334155; background:#0f172a; color:var(--text); font-size:14px; font-weight:600;"></select>
        </div>
        <div class="card-value" style="font-size: 12px; color: var(--muted); display:none;" data-testid="policy-name">—</div>
      </div>
      <div class="card">
        <div class="card-label">Root Table &amp; Cutoff</div>
        <div class="card-value" style="font-size: 16px;" data-testid="policy-rule">—</div>
      </div>
      <div class="card">
        <div class="card-label">Transaction Log Usage</div>
        <div class="card-value" data-testid="log-usage">—</div>
      </div>
      <div class="card">
        <div class="card-label">Last Run Status</div>
        <div class="card-value" style="font-size: 16px;" data-testid="run-status">Ready</div>
      </div>
    </div>

    <div class="actions">
      <button class="btn-scan" data-testid="btn-scan" onclick="runScan()">1. Scan Catalog &amp; DAG</button>
      <button class="btn-archive" data-testid="btn-archive" onclick="runArchive()">2. Archive to Parquet</button>
      <button class="btn-dry" data-testid="btn-dry-run" onclick="runPurge(true)">3. Dry-Run Purge</button>
      <button class="btn-live" data-testid="btn-live-purge" onclick="runPurge(false)">4. Live Zero-Lock Purge</button>
      <button class="btn-certify" data-testid="btn-certify" onclick="runCertify()">5. Issue Certificate</button>
      <button class="btn-verify" data-testid="btn-verify" onclick="runVerify()" disabled>6. Verify Authenticity</button>
    </div>

    <section class="section" data-testid="scan-section" style="display:none;">
      <div class="section-head">
        <h2>Phase 1 — Foreign-Key DAG &amp; Candidate Scan</h2>
      </div>
      <div class="dag-flow" data-testid="dag-flow"></div>
      <table>
        <thead>
          <tr><th>Table</th><th>Est. Rows</th><th>Size (MB)</th><th>Candidate Purge Rows</th></tr>
        </thead>
        <tbody data-testid="scan-table-body"></tbody>
      </table>
      <div data-testid="scan-warnings"></div>
    </section>

    <section class="section" data-testid="archive-section" style="display:none;">
      <div class="section-head">
        <h2>Phase 2 — Cold Apache Parquet Archives</h2>
      </div>
      <table>
        <thead>
          <tr><th>Table</th><th>Rows</th><th>Compression</th><th>File</th><th>SHA-256 Checksum</th></tr>
        </thead>
        <tbody data-testid="archive-table-body"></tbody>
      </table>
    </section>

    <section class="section" data-testid="purge-section" style="display:none;">
      <div class="section-head">
        <h2>Phase 3 — Adaptive Zero-Lock Purge Sentinel</h2>
      </div>
      <div class="ok-box" data-testid="purge-summary"></div>
      <table style="margin-top: 12px;">
        <thead>
          <tr><th>Table</th><th>Status</th><th>Rows Purged</th><th>Duration</th></tr>
        </thead>
        <tbody data-testid="purge-table-body"></tbody>
      </table>
    </section>

    <section class="section" data-testid="restore-section">
      <div class="section-head">
        <h2>1-Click Archive Browser &amp; Reverse Restore</h2>
        <div style="display:flex; gap:8px;">
          <button class="btn-restore btn-sm" data-testid="btn-restore-all" onclick="restoreAllDeleted()">↻ Restore All Deleted Data</button>
          <button class="btn-ghost btn-sm" data-testid="btn-refresh-archives" onclick="loadArchives()">Refresh Archives</button>
        </div>
      </div>
      <div style="font-size:12.5px; color:var(--muted); margin-bottom:10px;">
        Restore any archived Parquet snapshot directly back into your database with original IDs preserved (restore parent tables before child tables if foreign keys exist).
      </div>
      <table>
        <thead>
          <tr><th>Table</th><th>Archive File</th><th>Size</th><th>Created (UTC)</th><th>Action</th></tr>
        </thead>
        <tbody data-testid="restore-table-body">
          <tr><td colspan="5" style="color:var(--muted);">Loading archives...</td></tr>
        </tbody>
      </table>
      <div data-testid="restore-result"></div>
    </section>

    <section class="section" data-testid="cert-section" style="display:none;">
      <div class="section-head">
        <h2>Phase 4 — Cryptographic Compliance Certificate &amp; Verification</h2>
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
    </section>
  </main>

  <script>
    let latestCertJsonPath = null;

    function toggleGuide() {
      const el = document.getElementById('guide-steps');
      const btn = document.querySelector('[data-testid="btn-toggle-guide"]');
      const hidden = el.style.display === 'none';
      el.style.display = hidden ? 'grid' : 'none';
      btn.textContent = hidden ? 'Hide Guide' : 'Show Guide';
    }

    async function toggleSetup() {
      const sec = document.querySelector('[data-testid="setup-section"]');
      const opening = sec.style.display === 'none';
      sec.style.display = opening ? 'block' : 'none';
      if (opening) {
        await loadConfig();
      }
    }

    let schemaCache = { tables: [], columnsByTable: {}, foreignKeys: [] };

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

    async function selectPolicy() {
      const idx = parseInt(document.getElementById('policy-select').value, 10);
      await fetch('/api/policy/select', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ index: idx })
      });
      await loadStatus();
      await loadArchives();
      if (document.querySelector('[data-testid="setup-section"]').style.display !== 'none') {
        await loadConfig();
      }
    }

    async function addPolicy() {
      await fetch('/api/policy/add', { method: 'POST' });
      await loadStatus();
      const sec = document.querySelector('[data-testid="setup-section"]');
      sec.style.display = 'block';
      await loadConfig();
    }

    async function loadStatus() {
      const res = await fetch('/api/status');
      const data = await res.json();
      document.querySelector('[data-testid="driver-badge"]').textContent = data.driver.toUpperCase();
      document.querySelector('[data-testid="policy-subtitle"]').textContent = `Batch: ${data.maxBatchSize} | Log Threshold: ${data.maxLogPercent}%`;
      document.querySelector('[data-testid="policy-name"]').textContent = data.policyName;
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
      const sec = document.querySelector('[data-testid="scan-section"]');
      sec.style.display = 'block';

      const flow = document.querySelector('[data-testid="dag-flow"]');
      flow.innerHTML = data.deletionOrder.map((t, idx) => {
        const isLast = idx === data.deletionOrder.length - 1;
        const node = `<span class="dag-node ${isLast ? 'root' : ''}">${idx + 1}. ${t}${isLast ? ' (Root)' : ''}</span>`;
        return isLast ? node : node + '<span class="dag-arrow">→</span>';
      }).join('');

      document.querySelector('[data-testid="scan-table-body"]').innerHTML = data.tables.map(t =>
        `<tr><td><strong>${t.name}</strong></td><td>${t.estimatedRows.toLocaleString()}</td><td>${t.sizeMb.toFixed(2)}</td><td><strong>${t.candidateRows.toLocaleString()}</strong></td></tr>`
      ).join('');

      const warnEl = document.querySelector('[data-testid="scan-warnings"]');
      warnEl.innerHTML = (data.warnings || []).map(w => `<div class="warn-box">⚠ ${w}</div>`).join('');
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
      setBusy('Archive Complete');
    }

    async function runPurge(dryRun) {
      setBusy(dryRun ? 'Simulating Dry-Run...' : 'Executing Live Purge...');
      const res = await fetch(dryRun ? '/api/purge/dry-run' : '/api/purge/live', { method: 'POST' });
      const data = await res.json();
      document.querySelector('[data-testid="purge-section"]').style.display = 'block';
      const prefix = data.autoArchived ? '[Auto-archived to Parquet first for safety] ' : '';
      document.querySelector('[data-testid="purge-summary"]').textContent =
        `${prefix}${data.isDryRun ? 'DRY-RUN' : 'LIVE PURGE'} completed: ${data.totalRowsPurged.toLocaleString()} rows in ${data.totalDurationSeconds.toFixed(2)}s`;
      document.querySelector('[data-testid="purge-table-body"]').innerHTML = data.tables.map(t =>
        `<tr><td><strong>${t.tableName}</strong></td><td><span class="status-pill">${t.status}</span></td><td>${t.rowsPurged.toLocaleString()}</td><td>${t.durationSeconds.toFixed(2)}s</td></tr>`
      ).join('');
      await loadStatus();
      if (!dryRun) await loadArchives();
      setBusy(dryRun ? 'Dry-Run Complete' : 'Live Purge Complete');
    }

    async function loadArchives() {
      const res = await fetch('/api/archives');
      const data = await res.json();
      const tbody = document.querySelector('[data-testid="restore-table-body"]');
      if (!data.archives || data.archives.length === 0) {
        tbody.innerHTML = '<tr><td colspan="5" style="color:var(--muted);">No Parquet archives found yet. Click "2. Archive to Parquet" first.</td></tr>';
        return;
      }

      // Show latest archive per table first for clean 1-click restore UX
      const seen = new Set();
      const latest = data.archives.filter(a => {
        if (seen.has(a.tableName)) return false;
        seen.add(a.tableName);
        return true;
      });

      tbody.innerHTML = latest.map(a =>
        `<tr>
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
    loadArchives();
  </script>
</body>
</html>
""";
}
