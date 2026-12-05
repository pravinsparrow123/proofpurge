import type { Metadata } from 'next';
import { cookies } from 'next/headers';
import { LoginPortal } from '@/components/LoginPortal';
import { inspectTokenPayload, type LicenseSession } from '@/lib/plans';

export const dynamic = 'force-dynamic';

export const metadata: Metadata = {
  title: 'Customer Login & License Portal',
  description:
    'Sign in to inspect your ProofPurge license token, plan validity, expiration date, CLI activation command, and unlocked capabilities.',
};

export default async function LoginPage() {
  const cookieStore = await cookies();
  const raw = cookieStore.get('pp_session')?.value;
  let initialSession: LicenseSession | null = null;
  if (raw) {
    try {
      const parsed = JSON.parse(raw) as LicenseSession;
      // Re-validate stored session on SSR so expired/tampered cookies are never trusted
      const verified = inspectTokenPayload(parsed.email || '', parsed.token || '');
      initialSession = verified.isValid ? verified : null;
    } catch {
      initialSession = null;
    }
  }

  return (
    <main>
      <LoginPortal initialSession={initialSession} />
    </main>
  );
}
