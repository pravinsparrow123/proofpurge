'use client';

import { useState } from 'react';
import { PLAN_CATALOG, PlanTier } from '@/lib/plans';

export function PricingSection({ initialTier = 'community' }: { initialTier?: PlanTier }) {
  const [annual, setAnnual] = useState(false);
  const [selectedTier, setSelectedTier] = useState<PlanTier>(initialTier);
  const activePlan = PLAN_CATALOG[selectedTier];

  const simItems = [
    ['Max Retention Policies', activePlan.maxPolicies > 100000 ? 'Unlimited policies' : `Up to ${activePlan.maxPolicies} policy/policies`],
    ['Live Purge Row Limit', activePlan.maxRowsPerLivePurge == null ? 'Unlimited rows' : `${activePlan.maxRowsPerLivePurge.toLocaleString()} rows / live purge`],
    ['Azure Blob Storage', activePlan.allowAzureBlobStorage ? 'Enabled (Cool / Cold / Archive)' : 'Blocked (Local / NAS only)'],
    ['Linked Blob Columns', activePlan.allowLinkedBlobColumns ? 'Enabled' : 'Blocked'],
    ['Remote Cockpit (--host 0.0.0.0)', activePlan.allowRemoteUiHost ? 'Enabled (--host 0.0.0.0 + Auth)' : 'Blocked (127.0.0.1 only)'],
    ['QuestPDF Certificate', activePlan.unwatermarkedPdfCertificate ? 'Unwatermarked Compliance Seal' : 'Evaluation Watermark'],
  ];

  return (
    <section id="pricing" className="page-section">
      <div className="section-head">
        <h2>Transparent, Enforced Pricing Tiers</h2>
        <p>Start free on local databases, or unlock Azure Blob Storage, unlimited rows, and containerized team access.</p>
      </div>

      <div className="billing-toggle">
        <span>Monthly</span>
        <div
          className={`switch ${annual ? 'annual' : ''}`}
          onClick={() => setAnnual(a => !a)}
          role="switch"
          aria-checked={annual}
          tabIndex={0}
        />
        <span>
          Annual <span className="save-badge">Save 17%</span>
        </span>
      </div>

      <div className="pricing-grid">
        {(['community', 'pro', 'enterprise'] as PlanTier[]).map((tier) => {
          const p = PLAN_CATALOG[tier];
          const price = annual ? p.annualPriceUsd : p.monthlyPriceUsd;
          const suffix = price === 0 ? '/ forever' : annual ? '/ mo (billed yearly)' : '/ mo';
          return (
            <div key={tier} className={`price-card ${tier === 'pro' ? 'featured' : ''}`}>
              {tier === 'pro' && <div className="popular-tag">Most Popular</div>}
              <div className="tier-name">{p.displayName}</div>
              <div className="tier-desc">{p.description}</div>
              <div className="price-val">
                ${price} <span>{suffix}</span>
              </div>
              <ul className="tier-list">
                {p.features.map((f) => (
                  <li key={f.label}>
                    <span className={f.included ? 'chk' : 'lock'}>{f.included ? '✓' : '✕'}</span>
                    <span>{f.label}</span>
                  </li>
                ))}
              </ul>
              <button
                type="button"
                className={`btn ${tier === 'pro' ? 'btn-primary' : 'btn-ghost'}`}
                onClick={() => {
                  setSelectedTier(tier);
                  document.getElementById('simulator')?.scrollIntoView({ behavior: 'smooth', block: 'center' });
                }}
              >
                {tier === 'community' ? 'Active by Default' : `Inspect ${p.displayName} Limits`}
              </button>
            </div>
          );
        })}
      </div>

      <div className="sim-box" id="simulator">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: '10px', marginBottom: '14px' }}>
          <h3 style={{ fontSize: '1.1rem' }}>
            Runtime Entitlements Inspector (<code>PlanEntitlements</code>)
          </h3>
          <span style={{ fontSize: '0.84rem', color: 'var(--muted)' }}>
            Matches live C# enforcement in <code>DataLifecycleEngine.Core</code>
          </span>
        </div>
        <div className="sim-tabs">
          {(['community', 'pro', 'enterprise'] as PlanTier[]).map((tier) => {
            const p = PLAN_CATALOG[tier];
            return (
              <button
                key={tier}
                type="button"
                className={`sim-tab ${selectedTier === tier ? 'active' : ''}`}
                onClick={() => setSelectedTier(tier)}
              >
                {p.displayName} (${p.monthlyPriceUsd}{p.monthlyPriceUsd === 0 ? '' : '/mo'})
              </button>
            );
          })}
        </div>
        <div className="sim-grid">
          {simItems.map(([k, v]) => (
            <div key={k} className="sim-item">
              <small>{k}</small>
              <strong>{v}</strong>
            </div>
          ))}
        </div>
      </div>
    </section>
  );
}
