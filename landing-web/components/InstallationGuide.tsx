'use client';

import { useState } from 'react';
import Link from 'next/link';

type OsTab = 'windows' | 'linux' | 'macos' | 'docker';

function CopySnippet({ title, code, hint }: { title: string; code: string; hint?: string }) {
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
    <div style={{ marginBottom: '18px' }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'baseline', marginBottom: '4px' }}>
        <strong style={{ fontSize: '0.94rem', color: 'var(--text)' }}>{title}</strong>
        {hint && <span style={{ fontSize: '0.78rem', color: 'var(--muted)' }}>{hint}</span>}
      </div>
      <div className="code-block">
        <button type="button" className="copy-btn" onClick={handleCopy}>
          {copied ? 'Copied' : 'Copy'}
        </button>
        <pre>{code}</pre>
      </div>
    </div>
  );
}

export function InstallationGuide() {
  const [os, setOs] = useState<OsTab>('windows');
  const releaseBase = 'https://github.com/pravinsparrow123/proofpurge/releases/latest/download';

  return (
    <>
      <header className="docs-hero">
        <div className="parallax-photo-wrap">
          <div className="parallax-photo" />
        </div>
        <div className="matte-scrim" />
        <div style={{ position: 'relative', zIndex: 2, maxWidth: '840px' }}>
          <div className="eyebrow" style={{ marginBottom: '14px' }}>Downloads &amp; Installation</div>
          <h1 style={{ fontSize: 'clamp(2rem, 3.8vw, 3rem)', lineHeight: 1.12, marginBottom: '12px' }}>
            Install ProofPurge on Any Platform
          </h1>
          <p style={{ color: 'var(--muted)', fontSize: '1.02rem' }}>
            Self-contained single-file binaries (zero .NET or Docker prerequisites), signed Windows <code>.msi</code> enterprise installers, Linux <code>.deb</code>/<code>.rpm</code> packages, Homebrew, and multi-arch Docker images.
          </p>
        </div>
      </header>

      <div className="docs-wrap">
        <aside className="docs-toc">
          <div className="docs-toc-title">Installation</div>
          <a href="#platform">1. Choose Platform</a>
          <a href="#checksums">2. Verify SHA-256</a>
          <a href="#next">3. Next Steps</a>
          <div className="docs-toc-title" style={{ marginTop: '12px' }}>Related</div>
          <Link href="/docs">Setup &amp; DB Guide</Link>
          <Link href="/pricing">Pricing &amp; Limits</Link>
          <Link href="/login">Customer Login</Link>
        </aside>

        <div className="docs-body">
          <section id="platform" className="docs-section">
            <h2>1. Select Your Operating System</h2>
            <p>Pick your platform for one-click install commands and direct release artifacts:</p>

            <div className="sim-tabs" style={{ marginBottom: '22px' }}>
              <button type="button" className={`sim-tab ${os === 'windows' ? 'active' : ''}`} onClick={() => setOs('windows')}>
                Windows
              </button>
              <button type="button" className={`sim-tab ${os === 'linux' ? 'active' : ''}`} onClick={() => setOs('linux')}>
                Linux
              </button>
              <button type="button" className={`sim-tab ${os === 'macos' ? 'active' : ''}`} onClick={() => setOs('macos')}>
                macOS
              </button>
              <button type="button" className={`sim-tab ${os === 'docker' ? 'active' : ''}`} onClick={() => setOs('docker')}>
                Docker
              </button>
            </div>

            {os === 'windows' && (
              <div>
                <CopySnippet
                  title="Option A — WinGet Package Manager"
                  hint="Windows 10/11"
                  code={`winget install ProofPurge.CLI`}
                />
                <CopySnippet
                  title="Option B — One-Line PowerShell Installer"
                  hint="Verifies SHA-256 & adds to User PATH"
                  code={`irm https://proofpurge.dev/install.ps1 | iex`}
                />
                <CopySnippet
                  title="Option C — Enterprise Silent .msi Deployment"
                  hint="Intune / SCCM / GPO ready"
                  code={`msiexec /i ProofPurge-v1.1.0-win-x64.msi /quiet`}
                />
                <div style={{ display: 'flex', gap: '12px', flexWrap: 'wrap', marginTop: '8px' }}>
                  <a className="btn btn-primary" href={`${releaseBase}/ProofPurge-v1.1.0-win-x64.msi`}>
                    Download Enterprise .msi (win-x64)
                  </a>
                  <a className="btn btn-ghost" href={`${releaseBase}/proofpurge-v1.1.0-win-x64.zip`}>
                    Download Portable .zip (win-x64)
                  </a>
                </div>
              </div>
            )}

            {os === 'linux' && (
              <div>
                <CopySnippet
                  title="Option A — One-Line Shell Installer (x64 & ARM64)"
                  hint="Verifies SHA-256 & installs to /usr/local/bin"
                  code={`curl -fsSL https://proofpurge.dev/install.sh | sh`}
                />
                <CopySnippet
                  title="Option B — Debian / Ubuntu (.deb)"
                  hint="amd64 / arm64"
                  code={`curl -LO ${releaseBase}/proofpurge_1.1.0_amd64.deb\nsudo apt-get install -y ./proofpurge_1.1.0_amd64.deb`}
                />
                <CopySnippet
                  title="Option C — RHEL / Fedora / Rocky (.rpm)"
                  hint="x86_64 / aarch64"
                  code={`curl -LO ${releaseBase}/proofpurge-1.1.0-1.x86_64.rpm\nsudo dnf install -y ./proofpurge-1.1.0-1.x86_64.rpm`}
                />
                <CopySnippet
                  title="Option D — Docker Container"
                  code={`docker run --rm -p 127.0.0.1:5050:5050 -v $(pwd)/configs:/data/config ghcr.io/pravinsparrow123/proofpurge:latest`}
                />
              </div>
            )}

            {os === 'macos' && (
              <div>
                <CopySnippet
                  title="Option A — Homebrew Tap (Apple Silicon & Intel)"
                  hint="Recommended on macOS"
                  code={`brew install proofpurge/tap/proofpurge`}
                />
                <CopySnippet
                  title="Option B — One-Line Shell Installer"
                  hint="osx-arm64 & osx-x64"
                  code={`curl -fsSL https://proofpurge.dev/install.sh | sh`}
                />
              </div>
            )}

            {os === 'docker' && (
              <div>
                <CopySnippet
                  title="Multi-Arch Container Image (linux/amd64 & linux/arm64)"
                  hint="Non-root user + /api/health"
                  code={`docker pull ghcr.io/pravinsparrow123/proofpurge:latest\n\ndocker run -d --name proofpurge-cockpit \\\n  -p 5050:5050 \\\n  -e PROOFPURGE_UI_TOKEN="your-strong-token" \\\n  -v $(pwd)/configs:/data/config \\\n  -v $(pwd)/archives:/data/archives \\\n  -v $(pwd)/checkpoints:/data/checkpoints \\\n  -v $(pwd)/audit-certificates:/data/certificates \\\n  ghcr.io/pravinsparrow123/proofpurge:latest`}
                />
                <CopySnippet
                  title="Docker Compose (Cockpit + Optional Postgres & Azurite)"
                  code={`PROOFPURGE_UI_TOKEN="your-strong-token" docker compose up -d`}
                />
              </div>
            )}
          </section>

          <section id="checksums" className="docs-section">
            <h2>2. Verify Download Integrity (SHA-256)</h2>
            <p>
              Every GitHub Release includes <code>checksums.txt</code> so security teams can verify binaries before execution:
            </p>
            <CopySnippet
              title="Linux / macOS"
              code={`curl -LO ${releaseBase}/checksums.txt\nsha256sum -c checksums.txt --ignore-missing`}
            />
            <CopySnippet
              title="Windows PowerShell"
              code={`Get-FileHash .\\ProofPurge-v1.1.0-win-x64.msi -Algorithm SHA256`}
            />
          </section>

          <section id="next" className="docs-section">
            <h2>3. Launch &amp; Connect Your Database</h2>
            <p>Once installed, launch the Guided Web Cockpit or follow the full database setup guide:</p>
            <CopyCodeSimple />
            <div style={{ display: 'flex', gap: '12px', flexWrap: 'wrap', marginTop: '14px' }}>
              <Link className="btn btn-primary" href="/docs">Read Database Setup Guide →</Link>
              <Link className="btn btn-ghost" href="/login">Check License Validity</Link>
            </div>
          </section>
        </div>
      </div>
    </>
  );
}

function CopyCodeSimple() {
  return (
    <CopySnippet
      title="Verify Installation & Start Cockpit"
      code={`proofpurge --version\nproofpurge ui --open`}
    />
  );
}
