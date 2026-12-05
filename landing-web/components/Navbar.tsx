import Link from 'next/link';

export function Navbar() {
  return (
    <nav className="site-nav">
      <Link className="logo" href="/">
        <span className="logo-mark" /> ProofPurge
      </Link>
      <div className="nav-links">
        <Link href="/#features">Architecture</Link>
        <Link href="/pricing">Pricing</Link>
        <Link href="/docs">Docs</Link>
        <Link href="/#faq">FAQ</Link>
      </div>
      <div style={{ display: 'flex', gap: '10px', alignItems: 'center' }}>
        <Link className="btn btn-ghost" href="/login">Customer Login</Link>
        <Link className="btn btn-primary" href="/pricing">Compare Plans</Link>
      </div>
    </nav>
  );
}
