import { NextRequest, NextResponse } from 'next/server';
import { inspectTokenPayload, isValidEmail, LicenseSession, PLAN_CATALOG, resolvePlanTier } from '@/lib/plans';

export async function POST(req: NextRequest) {
  try {
    const body = (await req.json()) as { email?: string; token?: string };
    const email = (body.email ?? '').trim();
    const token = (body.token ?? '').trim();

    if (!email || !isValidEmail(email)) {
      return NextResponse.json(
        { message: 'Please enter a valid work or organization email address.' },
        { status: 400 }
      );
    }

    let session: LicenseSession | null = null;

    // If PROOFPURGE_COCKPIT_URL is configured and token is non-demo, validate against the live C# LicenseGuard API
    const cockpitUrl = process.env.PROOFPURGE_COCKPIT_URL?.trim();
    if (cockpitUrl && !token.endsWith('.demo_signature')) {
      try {
        const resp = await fetch(`${cockpitUrl.replace(/\/$/, '')}/api/license/login`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ email, token }),
        });
        const data = await resp.json();
        if (!resp.ok) {
          return NextResponse.json({ message: data.message || 'License validation failed.' }, { status: resp.status });
        }
        const tier = resolvePlanTier(data.plan);
        session = {
          email,
          token,
          maskedToken: data.maskedToken || 'UNLICENSED',
          isValid: Boolean(data.isValid),
          isLicensed: Boolean(data.isLicensed),
          isGracePeriod: Boolean(data.isGracePeriod),
          plan: tier,
          displayName: data.displayName || PLAN_CATALOG[tier].displayName,
          organization: data.organization || 'Licensed Organization',
          licenseId: data.licenseId || 'UNLICENSED',
          expiresAtUtc: data.expiresAtUtc || 'Never (Evaluation)',
          daysRemaining: data.daysRemaining ?? null,
          message: data.message || 'Validated',
          entitlements: PLAN_CATALOG[tier],
        };
      } catch {
        // Fall back to local pp_v1 payload inspection if Cockpit is offline
      }
    }

    if (!session) {
      session = inspectTokenPayload(email, token);
      if (!session.isValid) {
        return NextResponse.json({ message: session.message }, { status: 401 });
      }
    }

    const res = NextResponse.json(session, { status: 200 });
    res.cookies.set('pp_session', JSON.stringify(session), {
      httpOnly: true,
      sameSite: 'lax',
      path: '/',
      maxAge: 60 * 60 * 24 * 7,
    });
    return res;
  } catch (err) {
    const message = err instanceof Error ? err.message : 'Invalid license request.';
    return NextResponse.json({ message }, { status: 400 });
  }
}
