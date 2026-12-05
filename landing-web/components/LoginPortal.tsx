'use client';

import { useState } from 'react';
import Link from 'next/link';
import { LicenseSession, PlanTier } from '@/lib/plans';

function encodeB64Url(obj: object) {
  const bytes = new TextEncoder().encode(JSON.stringify(obj));
  let binary = '';
  for (const b of bytes) binary += String.fromCharCode(b);
  return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}

export function LoginPortal({ initialSession }: { initialSession: LicenseSession | null }) {
  const [session, setSession] = useState<LicenseSession | null>(initialSession);
  const [email, setEmail] = useState(initialSession?.email ?? '');
  const [token, setToken] = useState(initialSession?.token ?? '');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [showToken, setShowToken] = useState(false);
  const [copyMsg, setCopyMsg] = useState('');

  const fillSample = (tier: PlanTier) => {
    setEmail(tier === 'community' ? 'eval@company.com' : `platform@${tier}-acme.com`);
    if (tier === 'community') {
      setToken('');
      return;
    }
    const exp = new Date(Date.now() + 90 * 86_400_000).toISOString();
    const payload = {
      licenseId: tier === 'pro' ? 'LIC-PRO-2026' : 'LIC-ENT-2026',
      organization: tier === 'pro' ? 'Acme DataOps (Pro)' : 'Acme Global (Enterprise)',
      plan: tier,
      maxDatabases: tier === 'pro' ? 10 : 999,
      issuedAtUtc: new Date().toISOString(),
      expiresAtUtc: exp,
      gracePeriodDays: 7,
    };
    setToken(`pp_v1.${encodeB64Url(payload)}.demo_signature`);
  };

  const handleLogin = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);

    const trimmedEmail = email.trim();
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(trimmedEmail)) {
      setError('Please enter a valid work or organization email address.');
      return;
    }

    const trimmedToken = token.trim();
    if (trimmedToken) {
      const parts = trimmedToken.split('.');
      if (parts.length !== 3 || parts[0] !== 'pp_v1' || !parts[1] || !parts[2]) {
        setError('Invalid token format. Expected pp_v1.<payload>.<signature>.');
        return;
      }
    }

    setLoading(true);
    try {
      const resp = await fetch('/api/license/login', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email: trimmedEmail, token: trimmedToken }),
      });
      const data = await resp.json();
      if (!resp.ok) {
        throw new Error(data.message || 'Sign-in failed.');
      }
      setSession(data as LicenseSession);
      setShowToken(false);
      setCopyMsg('');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Sign-in failed.');
    } finally {
      setLoading(false);
    }
  };

  const handleLogout = async () => {
    await fetch('/api/license/logout', { method: 'POST' });
    setSession(null);
    setError(null);
    setShowToken(false);
    setCopyMsg('');
  };

  const copyText = async (text: string, msg: string) => {
    if (!text) {
      setCopyMsg(msg);
      return;
    }
    try {
      await navigator.clipboard.writeText(text);
      setCopyMsg(msg);
    } catch {
      setCopyMsg('Clipboard unavailable in this browser context.');
    }
  };

  return (
    <div className="login-shell">
      <div className="parallax-photo-wrap">
        <div className="parallax-photo" />
      </div>
      <div className="matte-scrim" />

      <div className="login-card">
        {!session ? (
          <form onSubmit={handleLogin}>
            <div className="eyebrow" style={{ marginBottom: '12px' }}>Customer Account &amp; License Portal</div>
            <h1 style={{ fontSize: '1.75rem', marginBottom: '8px' }}>Check Your Plan Validity &amp; Token</h1>
            <p style={{ color: 'var(--muted)', fontSize: '0.92rem', marginBottom: '20px' }}>
              Sign in with your organization email and ProofPurge license token (<code>pp_v1...</code>) to verify expiration, remaining days, CLI activation commands, and unlocked capabilities.
            </p>

            {error && <div className="portal-err">{error}</div>}

            <div className="portal-field">
              <label htmlFor="email">Work / Organization Email</label>
              <input
                id="email"
                type="email"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                placeholder="dba@company.com"
              />
            </div>

            <div className="portal-field">
              <label htmlFor="token">License Token (leave blank for Community Free)</label>
              <textarea
                id="token"
                rows={3}
                value={token}
                onChange={(e) => setToken(e.target.value)}
                placeholder="pp_v1.eyJsaWNlbnNlSWQiOi..."
              />
            </div>

            <div className="sample-row">
              <span style={{ fontSize: '0.78rem', color: 'var(--muted)', alignSelf: 'center' }}>Try sample:</span>
              <button type="button" className="sample-chip" onClick={() => fillSample('community')}>Community ($0)</button>
              <button type="button" className="sample-chip" onClick={() => fillSample('pro')}>Pro ($299/mo)</button>
              <button type="button" className="sample-chip" onClick={() => fillSample('enterprise')}>Enterprise ($999/mo)</button>
            </div>

            <button className="btn btn-primary" style={{ width: '100%' }} type="submit" disabled={loading}>
              {loading ? 'Verifying...' : 'Sign In & Check Plan Validity'}
            </button>
          </form>
        ) : (
          <div>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: '10px', marginBottom: '18px' }}>
              <div>
                <div style={{ fontSize: '0.82rem', color: 'var(--muted)' }}>{session.email}</div>
                <h2 style={{ fontSize: '1.35rem', fontWeight: 700 }}>{session.organization}</h2>
              </div>
              <span className="plan-pill">{session.displayName.toUpperCase()}</span>
            </div>

            <div className="sim-grid" style={{ marginBottom: '18px' }}>
              <div className="sim-item"><small>License ID</small><strong>{session.licenseId}</strong></div>
              <div className="sim-item"><small>Status</small><strong>{session.isGracePeriod ? 'Grace Period' : session.isLicensed ? 'Active (Signed)' : 'Community Free'}</strong></div>
              <div className="sim-item"><small>Expires (UTC)</small><strong>{session.expiresAtUtc}</strong></div>
              <div className="sim-item"><small>Validity Remaining</small><strong>{session.daysRemaining != null ? `${session.daysRemaining} days left` : 'Unlimited'}</strong></div>
            </div>

            <div style={{ marginBottom: '18px' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: '8px' }}>
                <span style={{ fontSize: '0.8rem', color: 'var(--muted)', fontWeight: 600 }}>Active License Token</span>
                <div style={{ display: 'flex', gap: '8px' }}>
                  <button type="button" className="sample-chip" onClick={() => setShowToken(s => !s)}>
                    {showToken ? 'Hide Token' : 'Show Token'}
                  </button>
                  <button
                    type="button"
                    className="sample-chip"
                    onClick={() => copyText(session.token, session.token ? 'Token copied.' : 'No paid token in Community mode.')}
                  >
                    Copy Token
                  </button>
                  <button
                    type="button"
                    className="sample-chip"
                    onClick={() => copyText(`export PROOFPURGE_LICENSE_KEY="${session.token}"`, 'Copied CLI export command.')}
                  >
                    Copy CLI Export
                  </button>
                </div>
              </div>
              <div className="token-box">
                {!session.token
                  ? 'UNLICENSED (Community Evaluation Mode)'
                  : showToken
                    ? session.token
                    : session.maskedToken}
              </div>
            </div>

            <div style={{ fontSize: '0.8rem', color: 'var(--muted)', fontWeight: 600, marginBottom: '8px' }}>
              Included Capabilities &amp; Limits
            </div>
            <div className="sim-grid" style={{ marginBottom: '20px' }}>
              <div className="sim-item">
                <small>Max Policies</small>
                <strong>{session.entitlements.maxPolicies > 100000 ? 'Unlimited' : `${session.entitlements.maxPolicies} policy/policies`}</strong>
              </div>
              <div className="sim-item">
                <small>Live Purge Row Limit</small>
                <strong>{session.entitlements.maxRowsPerLivePurge == null ? 'Unlimited' : `${session.entitlements.maxRowsPerLivePurge.toLocaleString()} rows`}</strong>
              </div>
              <div className="sim-item">
                <small>Azure Blob Storage</small>
                <strong>{session.entitlements.allowAzureBlobStorage ? 'Unlocked' : 'Locked (Upgrade to Pro)'}</strong>
              </div>
              <div className="sim-item">
                <small>Linked Blob Columns</small>
                <strong>{session.entitlements.allowLinkedBlobColumns ? 'Unlocked' : 'Locked (Upgrade to Pro)'}</strong>
              </div>
              <div className="sim-item">
                <small>Remote UI (--host 0.0.0.0)</small>
                <strong>{session.entitlements.allowRemoteUiHost ? 'Unlocked' : 'Locked (Enterprise)'}</strong>
              </div>
              <div className="sim-item">
                <small>QuestPDF Seal</small>
                <strong>{session.entitlements.unwatermarkedPdfCertificate ? 'Unwatermarked' : 'Evaluation Watermark'}</strong>
              </div>
            </div>

            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: '10px' }}>
              <span style={{ fontSize: '0.82rem', color: 'var(--sage)' }}>{copyMsg}</span>
              <div style={{ display: 'flex', gap: '10px' }}>
                <Link className="btn btn-ghost" href="/pricing">Compare Plans</Link>
                <button type="button" className="btn btn-primary" onClick={handleLogout}>Sign Out</button>
              </div>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
