'use client';

import { useEffect, useState } from 'react';
import Link from 'next/link';
import { PricingSection } from './PricingSection';

export function HomeInteractive() {
  const [scrollY, setScrollY] = useState(0);
  const [slide, setSlide] = useState(0);

  useEffect(() => {
    const onScroll = () => setScrollY(window.scrollY);
    window.addEventListener('scroll', onScroll, { passive: true });
    return () => window.removeEventListener('scroll', onScroll);
  }, []);

  const jumpToSlide = (idx: number) => {
    setSlide(idx);
    document.getElementById('showcase')?.scrollIntoView({ behavior: 'smooth', block: 'center' });
  };

  return (
    <>
      <header className="hero">
        <div className="parallax-photo-wrap">
          <div
            className="parallax-photo"
            style={{ transform: `scale(1.12) translate3d(0, ${(scrollY * 0.22).toFixed(1)}px, 0)` }}
          />
        </div>
        <div className="matte-scrim" />

        <div className="hero-copy">
          <div className="eyebrow">SQL Server · PostgreSQL · Azure Blob Storage</div>
          <h1>
            Shrink Production Databases <span className="muted-accent">Without Locks or Regrets.</span>
          </h1>
          <p className="hero-sub">
            Autonomous foreign-key cascade purging with pre-delete Snappy Parquet backups,
            Azure Blob tiering, 1-click idempotent restore, and cryptographically signed GDPR/DPDP compliance certificates.
          </p>
          <div className="hero-cta">
            <Link className="btn btn-primary" href="/pricing">View Pricing Tiers</Link>
            <Link className="btn btn-ghost" href="/login">Customer Login &amp; Token Check</Link>
          </div>
          <div className="hero-stats">
            <div className="stat"><strong>80–90%</strong><span>Parquet compression savings</span></div>
            <div className="stat"><strong>Zero-Lock</strong><span>2,000-row adaptive micro-batches</span></div>
            <div className="stat"><strong>ECDSA P-256</strong><span>Offline tamper-proof licensing</span></div>
          </div>
        </div>

        <div className="hero-visual">
          <div
            className="matte-card"
            style={{ transform: `translate3d(0, ${(scrollY * -0.10).toFixed(1)}px, 0)` }}
            onClick={() => jumpToSlide(0)}
          >
            <div className="card-kicker">Topological Cascade DAG (Kahn&apos;s Algorithm)</div>
            <div className="dag-pills">
              <span className="dag-chip">1. OrderItems</span> →
              <span className="dag-chip">2. Shipments</span> →
              <span className="dag-chip">3. Orders</span> →
              <span className="dag-chip root">4. Accounts (Root)</span>
            </div>
            <div className="card-hint">Click to inspect pipeline →</div>
          </div>

          <div
            className="matte-card"
            style={{ transform: `translate3d(0, ${(scrollY * -0.18).toFixed(1)}px, 0)` }}
            onClick={() => jumpToSlide(2)}
          >
            <div className="card-kicker">Transaction Log Sentinel</div>
            <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '0.86rem' }}>
              <span style={{ color: 'var(--muted)' }}>Live DB Log Utilization</span>
              <strong style={{ color: 'var(--sage)' }}>18.4% / 65% max</strong>
            </div>
            <div className="meter-track"><div className="meter-fill" /></div>
            <div className="card-hint">Click to inspect throttling →</div>
          </div>

          <div
            className="matte-card"
            style={{ transform: `translate3d(0, ${(scrollY * -0.26).toFixed(1)}px, 0)` }}
            onClick={() => jumpToSlide(3)}
          >
            <div className="card-kicker">Cryptographic Audit &amp; 1-Click Restore</div>
            <div style={{ fontSize: '0.85rem', color: 'var(--muted)' }}>
              SHA-256 Parquet + QuestPDF Seal · <code>DBCC CHECKIDENT</code> &amp; PostgreSQL <code>setval()</code> reseed
            </div>
            <div className="card-hint">Click to inspect restore &amp; seal →</div>
          </div>
        </div>
      </header>

      <section id="features" className="page-section">
        <div className="section-head">
          <h2>Engineered for Production Safety</h2>
          <p>Click any stage below to slide through the architecture with minimal telemetry schematics.</p>
        </div>

        <div className="slide-shell" id="showcase">
          <div className="slide-nav">
            <div className="slide-tabs">
              {['01 · Scan DAG', '02 · Parquet & Azure', '03 · Micro-Batch Purge', '04 · Certify & Restore'].map((label, idx) => (
                <button
                  key={label}
                  type="button"
                  className={`slide-tab ${slide === idx ? 'active' : ''}`}
                  onClick={() => setSlide(idx)}
                >
                  {label}
                </button>
              ))}
            </div>
            <div className="slide-arrows">
              <button type="button" className="arrow-btn" onClick={() => setSlide((slide + 3) % 4)} aria-label="Previous slide">←</button>
              <button type="button" className="arrow-btn" onClick={() => setSlide((slide + 1) % 4)} aria-label="Next slide">→</button>
            </div>
          </div>

          <div className="slide-viewport">
            <div className="slide-track" style={{ transform: `translate3d(-${slide * 100}%, 0, 0)` }}>
              <div className="slide-panel">
                <div>
                  <div className="feature-num">STAGE 01 / CATALOG &amp; TOPOLOGY</div>
                  <h3 style={{ fontSize: '1.4rem', marginBottom: '10px' }}>Zero-Guesswork Dependency Mapping</h3>
                  <p style={{ color: 'var(--muted)', marginBottom: '14px' }}>
                    Inspects SQL Server and PostgreSQL foreign keys, flags missing FK indexes, warns on <code>AFTER DELETE</code> triggers and <code>ON DELETE CASCADE</code> rules, and isolates self-referencing hierarchies.
                  </p>
                  <code>proofpurge scan -c retention-policy.yaml</code>
                </div>
                <div className="slide-graphic">
                  <svg viewBox="0 0 320 160" fill="none" xmlns="http://www.w3.org/2000/svg">
                    <line x1="65" y1="45" x2="150" y2="80" stroke="#78909c" strokeWidth="1.5" strokeDasharray="4 3" />
                    <line x1="65" y1="115" x2="150" y2="80" stroke="#78909c" strokeWidth="1.5" strokeDasharray="4 3" />
                    <line x1="170" y1="80" x2="255" y2="80" stroke="#7c9a89" strokeWidth="2" />
                    <rect x="20" y="27" width="82" height="34" rx="6" fill="#1d2126" stroke="rgba(255,255,255,0.18)" />
                    <text x="61" y="48" fill="#eceef2" fontSize="10" textAnchor="middle" fontFamily="monospace">OrderItems</text>
                    <rect x="20" y="97" width="82" height="34" rx="6" fill="#1d2126" stroke="rgba(255,255,255,0.18)" />
                    <text x="61" y="118" fill="#eceef2" fontSize="10" textAnchor="middle" fontFamily="monospace">Shipments</text>
                    <rect x="130" y="63" width="66" height="34" rx="6" fill="#1d2126" stroke="rgba(255,255,255,0.22)" />
                    <text x="163" y="84" fill="#c2b5a3" fontSize="10" textAnchor="middle" fontFamily="monospace">Orders</text>
                    <rect x="226" y="63" width="76" height="34" rx="6" fill="#23282e" stroke="#7c9a89" />
                    <text x="264" y="84" fill="#eceef2" fontSize="10" textAnchor="middle" fontFamily="monospace">Accounts</text>
                  </svg>
                </div>
              </div>

              <div className="slide-panel">
                <div>
                  <div className="feature-num">STAGE 02 / COLUMNAR ARCHIVAL</div>
                  <h3 style={{ fontSize: '1.4rem', marginBottom: '10px' }}>Snappy Parquet + Azure Blob Tiering</h3>
                  <p style={{ color: 'var(--muted)', marginBottom: '14px' }}>
                    Streams candidate rows into Snappy-compressed <code>.parquet</code> snapshots with SHA-256 checksums, plus external files linked via <code>linked_blob_columns</code>, directly to local NAS or Azure Cool/Archive containers.
                  </p>
                  <code>proofpurge archive -c retention-policy.yaml</code>
                </div>
                <div className="slide-graphic">
                  <svg viewBox="0 0 320 160" fill="none" xmlns="http://www.w3.org/2000/svg">
                    <rect x="28" y="30" width="90" height="100" rx="8" fill="#1d2126" stroke="rgba(255,255,255,0.16)" />
                    <line x1="42" y1="56" x2="104" y2="56" stroke="#78909c" strokeWidth="2" />
                    <line x1="42" y1="74" x2="104" y2="74" stroke="#78909c" strokeWidth="2" />
                    <line x1="42" y1="92" x2="88" y2="92" stroke="#78909c" strokeWidth="2" />
                    <text x="73" y="116" fill="#9aa1ab" fontSize="9" textAnchor="middle" fontFamily="monospace">RAW ROWS</text>
                    <path d="M134 80 H178" stroke="#c2b5a3" strokeWidth="1.8" />
                    <path d="M172 74 L180 80 L172 86" stroke="#c2b5a3" strokeWidth="1.8" fill="none" />
                    <rect x="196" y="46" width="96" height="68" rx="8" fill="#23282e" stroke="#7c9a89" />
                    <text x="244" y="76" fill="#eceef2" fontSize="11" textAnchor="middle" fontFamily="monospace">.parquet</text>
                    <text x="244" y="96" fill="#7c9a89" fontSize="9" textAnchor="middle" fontFamily="monospace">-88% SIZE · SHA256</text>
                  </svg>
                </div>
              </div>

              <div className="slide-panel">
                <div>
                  <div className="feature-num">STAGE 03 / ZERO-LOCK SENTINEL</div>
                  <h3 style={{ fontSize: '1.4rem', marginBottom: '10px' }}>Adaptive Micro-Batches &amp; WAL Checkpoints</h3>
                  <p style={{ color: 'var(--muted)', marginBottom: '14px' }}>
                    Deletes in 2,000-row batches while sampling transaction log space before every batch, pausing automatically above <code>max_transaction_log_percent</code> and saving SQLite WAL checkpoints for <code>--resume</code>.
                  </p>
                  <code>proofpurge purge --live --resume -c retention-policy.yaml</code>
                </div>
                <div className="slide-graphic">
                  <svg viewBox="0 0 320 160" fill="none" xmlns="http://www.w3.org/2000/svg">
                    <rect x="30" y="34" width="260" height="22" rx="6" fill="#1d2126" stroke="rgba(255,255,255,0.14)" />
                    <rect x="34" y="38" width="76" height="14" rx="4" fill="#7c9a89" />
                    <line x1="205" y1="26" x2="205" y2="64" stroke="#c2b5a3" strokeWidth="1.5" strokeDasharray="3 2" />
                    <text x="205" y="77" fill="#c2b5a3" fontSize="9" textAnchor="middle" fontFamily="monospace">65% LOG GUARD</text>
                    <rect x="30" y="96" width="74" height="32" rx="6" fill="#1d2126" stroke="rgba(255,255,255,0.16)" />
                    <text x="67" y="116" fill="#eceef2" fontSize="9" textAnchor="middle" fontFamily="monospace">BATCH 1</text>
                    <rect x="123" y="96" width="74" height="32" rx="6" fill="#1d2126" stroke="rgba(255,255,255,0.16)" />
                    <text x="160" y="116" fill="#eceef2" fontSize="9" textAnchor="middle" fontFamily="monospace">BATCH 2</text>
                    <rect x="216" y="96" width="74" height="32" rx="6" fill="#23282e" stroke="#7c9a89" />
                    <text x="253" y="116" fill="#7c9a89" fontSize="9" textAnchor="middle" fontFamily="monospace">WAL SAVED</text>
                  </svg>
                </div>
              </div>

              <div className="slide-panel">
                <div>
                  <div className="feature-num">STAGE 04 / COMPLIANCE &amp; RECOVERY</div>
                  <h3 style={{ fontSize: '1.4rem', marginBottom: '10px' }}>Signed Certificates &amp; Idempotent Restore</h3>
                  <p style={{ color: 'var(--muted)', marginBottom: '14px' }}>
                    Generates HMAC-SHA256 JSON + QuestPDF certificates tied to <code>--run-id</code>, and restores only missing rows in Parent-to-Child order with schema-drift reconciliation and automatic identity/sequence reseeding.
                  </p>
                  <code>proofpurge certify --run-id RUN-01 -c retention-policy.yaml</code>
                </div>
                <div className="slide-graphic">
                  <svg viewBox="0 0 320 160" fill="none" xmlns="http://www.w3.org/2000/svg">
                    <path d="M160 22 L214 42 V82 C214 114 190 132 160 142 C130 132 106 114 106 82 V42 L160 22 Z" fill="#1d2126" stroke="#c2b5a3" strokeWidth="1.6" />
                    <path d="M140 82 L154 96 L182 66" stroke="#7c9a89" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" />
                    <text x="54" y="84" fill="#9aa1ab" fontSize="9" textAnchor="middle" fontFamily="monospace">HMAC-256</text>
                    <text x="266" y="84" fill="#9aa1ab" fontSize="9" textAnchor="middle" fontFamily="monospace">RESEED()</text>
                  </svg>
                </div>
              </div>
            </div>
          </div>
        </div>

        <div className="features-grid">
          <div className="feature-card">
            <div className="feature-num">01 / DIALECT PARITY</div>
            <h3>SQL Server &amp; PostgreSQL</h3>
            <p>Dialect-aware catalog discovery, <code>NpgsqlBinaryImporter</code> COPY restore, <code>ON CONFLICT DO NOTHING</code>, and automatic identity/sequence reseeding.</p>
          </div>
          <div className="feature-card">
            <div className="feature-num">02 / CLOUD STORAGE</div>
            <h3>Azure Blob &amp; Linked Blobs</h3>
            <p>Stream Parquet snapshots and unstructured files directly to Azure Cool/Archive tiers and purge/restore blobs linked via <code>linked_blob_columns</code>.</p>
          </div>
          <div className="feature-card">
            <div className="feature-num">03 / SCHEMA GUARDS</div>
            <h3>Schema Drift &amp; Edge Cases</h3>
            <p>Detects <code>AFTER DELETE</code> triggers and <code>ON DELETE CASCADE</code> in Scan, handles self-referencing FKs bottom-up, and reconciles dropped/new columns on restore.</p>
          </div>
          <div className="feature-card">
            <div className="feature-num">04 / RESILIENCE</div>
            <h3>Crash-Resilient Checkpoints</h3>
            <p>SQLite WAL checkpointing after every micro-batch lets interrupted purges resume cleanly with <code>--resume</code> without duplicating work.</p>
          </div>
          <div className="feature-card">
            <div className="feature-num">05 / SECURITY</div>
            <h3>Secret &amp; Cockpit Security</h3>
            <p>Supports <code>${'{ENV_VAR}'}</code> secret substitution in YAML, loopback-only default binding, and Bearer/Basic auth when exposed via <code>--host 0.0.0.0</code>.</p>
          </div>
          <div className="feature-card">
            <div className="feature-num">06 / COMPLIANCE</div>
            <h3>Signed Audit Certificates</h3>
            <p>Emits HMAC-SHA256 signed JSON + QuestPDF certificates tied to <code>--run-id</code> for GDPR Art. 17, DPDP Act 2023, and HIPAA audits.</p>
          </div>
        </div>
      </section>

      <section id="enforcement" className="page-section parallax-band">
        <div className="parallax-photo-wrap">
          <div
            className="parallax-photo"
            style={{ transform: `scale(1.12) translate3d(0, ${(scrollY * 0.14).toFixed(1)}px, 0)` }}
          />
        </div>
        <div className="matte-scrim" />
        <div className="band-inner">
          <div>
            <div className="eyebrow">LicenseGuard + PlanEntitlements</div>
            <h2 style={{ fontSize: '1.95rem', fontWeight: 700, marginBottom: '14px' }}>Offline-First ECDSA P-256 Entitlements</h2>
            <p style={{ color: 'var(--muted)', marginBottom: '16px' }}>
              Every CLI command and Web Cockpit endpoint validates your signed <code>pp_v1</code> token offline with a 7-day grace period and SQLite monotonic clock-rollback protection—enforcing exact plan limits in real time.
            </p>
            <Link className="btn btn-ghost" href="/login">Verify Your Token in Customer Portal →</Link>
          </div>
          <div className="terminal">
            <div><span className="t-cmd">$ export PROOFPURGE_LICENSE_KEY=&quot;pp_v1.eyJwbGFuIjoicHJvIn0...&quot;</span></div>
            <div style={{ marginTop: '8px' }}><span className="t-cmd">$ proofpurge archive -c retention-policy.yaml</span></div>
            <div className="t-ok">✓ License verified: Acme Corp [PRO] (Azure Blob + Unlimited Rows)</div>
            <div className="t-ok">✓ Archived 125,400 rows to azure://proofpurge-archives/orders.parquet</div>
            <div style={{ marginTop: '10px' }}><span className="t-cmd">$ proofpurge ui --host 0.0.0.0</span></div>
            <div className="t-warn">Plan Restriction (Pro): Binding non-loopback host &apos;0.0.0.0&apos; requires an Enterprise license.</div>
          </div>
        </div>
      </section>

      <PricingSection />

      <section id="faq" className="page-section" style={{ paddingTop: '24px' }}>
        <div className="section-head">
          <h2>Frequently Asked Questions</h2>
          <p>Technical answers on zero-downtime SQL Server &amp; PostgreSQL archiving, Azure Blob retention, and compliance proofs.</p>
        </div>
        <div className="faq-list">
          <details className="faq-item" open>
            <summary>How does ProofPurge purge old SQL Server and PostgreSQL rows without locking tables?</summary>
            <p>ProofPurge executes adaptive 2,000-row micro-batch deletes instead of monolithic <code>DELETE</code> transactions. Before every batch, it samples <code>sys.dm_db_log_space_usage</code> (SQL Server) or <code>pg_stat_replication</code> (PostgreSQL) and pauses automatically when log utilization crosses your threshold.</p>
          </details>
          <details className="faq-item">
            <summary>How are foreign-key cascades, triggers, and self-referencing tables handled?</summary>
            <p>Kahn&apos;s topological sort computes the exact leaf-to-root deletion order across multi-level child tables. During <code>proofpurge scan</code>, the engine warns about <code>AFTER DELETE</code> triggers and database-level <code>ON DELETE CASCADE</code> constraints, and deletes self-referencing hierarchies bottom-up.</p>
          </details>
          <details className="faq-item">
            <summary>Can I restore archived Apache Parquet snapshots and Azure Blobs back to production?</summary>
            <p>Yes. Restore runs in Parent-to-Child order with schema-drift reconciliation. On SQL Server it uses <code>#RestoreStage</code> + <code>NOT EXISTS</code> and <code>DBCC CHECKIDENT</code> reseed; on PostgreSQL it uses <code>NpgsqlBinaryImporter</code> with <code>OVERRIDING SYSTEM VALUE ... ON CONFLICT DO NOTHING</code> and <code>setval()</code> reseeding.</p>
          </details>
        </div>
      </section>
    </>
  );
}
