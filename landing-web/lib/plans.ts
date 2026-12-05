export type PlanTier = 'community' | 'pro' | 'enterprise';

export interface PlanEntitlements {
  plan: PlanTier;
  displayName: string;
  monthlyPriceUsd: number;
  annualPriceUsd: number;
  maxPolicies: number;
  maxRowsPerLivePurge: number | null; // null = unlimited
  allowAzureBlobStorage: boolean;
  allowLinkedBlobColumns: boolean;
  allowRemoteUiHost: boolean;
  unwatermarkedPdfCertificate: boolean;
  description: string;
  features: { label: string; included: boolean }[];
}

export const PLAN_CATALOG: Record<PlanTier, PlanEntitlements> = {
  community: {
    plan: 'community',
    displayName: 'Community',
    monthlyPriceUsd: 0,
    annualPriceUsd: 0,
    maxPolicies: 1,
    maxRowsPerLivePurge: 50_000,
    allowAzureBlobStorage: false,
    allowLinkedBlobColumns: false,
    allowRemoteUiHost: false,
    unwatermarkedPdfCertificate: false,
    description: 'Evaluation & single-policy local database cleanup.',
    features: [
      { label: 'Up to 1 retention policy', included: true },
      { label: 'Up to 50,000 rows per live purge (unlimited dry-run)', included: true },
      { label: 'Local / NAS Parquet & Blob storage', included: true },
      { label: 'Loopback Web Cockpit (127.0.0.1)', included: true },
      { label: 'Azure Blob Storage & linked_blob_columns', included: false },
      { label: 'Remote Cockpit (--host 0.0.0.0)', included: false },
    ],
  },
  pro: {
    plan: 'pro',
    displayName: 'Pro',
    monthlyPriceUsd: 299,
    annualPriceUsd: 249,
    maxPolicies: 10,
    maxRowsPerLivePurge: null,
    allowAzureBlobStorage: true,
    allowLinkedBlobColumns: true,
    allowRemoteUiHost: false,
    unwatermarkedPdfCertificate: true,
    description: 'Production SQL Server & PostgreSQL teams with Azure Blob archival.',
    features: [
      { label: 'Up to 10 retention policies', included: true },
      { label: 'Unlimited rows per live purge', included: true },
      { label: 'Azure Blob Storage (Cool / Cold / Archive tiers)', included: true },
      { label: 'Database linked_blob_columns auto-purge & restore', included: true },
      { label: 'Unwatermarked QuestPDF compliance seals', included: true },
      { label: 'Remote Cockpit (--host 0.0.0.0)', included: false },
    ],
  },
  enterprise: {
    plan: 'enterprise',
    displayName: 'Enterprise',
    monthlyPriceUsd: 999,
    annualPriceUsd: 829,
    maxPolicies: 2_147_483_647,
    maxRowsPerLivePurge: null,
    allowAzureBlobStorage: true,
    allowLinkedBlobColumns: true,
    allowRemoteUiHost: true,
    unwatermarkedPdfCertificate: true,
    description: 'Multi-policy compliance, Docker/K8s remote Cockpit & RBAC auth.',
    features: [
      { label: 'Unlimited retention policies', included: true },
      { label: 'Unlimited rows per live purge', included: true },
      { label: 'Azure Blob Storage + linked_blob_columns', included: true },
      { label: 'Remote Web Cockpit (--host 0.0.0.0 + Bearer/Basic Auth)', included: true },
      { label: 'Unwatermarked QuestPDF + org license stamping', included: true },
      { label: '7-day offline grace + clock-rollback protection', included: true },
    ],
  },
};

export interface LicenseSession {
  email: string;
  token: string;
  maskedToken: string;
  isValid: boolean;
  isLicensed: boolean;
  isGracePeriod: boolean;
  plan: PlanTier;
  displayName: string;
  organization: string;
  licenseId: string;
  expiresAtUtc: string;
  daysRemaining: number | null;
  message: string;
  entitlements: PlanEntitlements;
}

export function resolvePlanTier(plan?: string | null): PlanTier {
  const p = (plan ?? 'community').trim().toLowerCase();
  if (p === 'pro' || p === 'professional') return 'pro';
  if (p === 'enterprise' || p === 'ent') return 'enterprise';
  return 'community';
}

export function isValidEmail(email: string): boolean {
  return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim());
}

export function inspectTokenPayload(email: string, rawToken: string): LicenseSession {
  const cleanEmail = email.trim();
  if (!cleanEmail || !isValidEmail(cleanEmail)) {
    throw new Error('Please enter a valid work or organization email address.');
  }

  const token = rawToken.trim();
  if (!token) {
    const ent = PLAN_CATALOG.community;
    return {
      email: cleanEmail,
      token: '',
      maskedToken: 'UNLICENSED',
      isValid: true,
      isLicensed: false,
      isGracePeriod: false,
      plan: 'community',
      displayName: ent.displayName,
      organization: 'Community / Evaluation',
      licenseId: 'UNLICENSED',
      expiresAtUtc: 'Never (Evaluation)',
      daysRemaining: null,
      message: 'Running in Community / Evaluation mode.',
      entitlements: ent,
    };
  }

  const parts = token.split('.');
  if (parts.length !== 3 || parts[0] !== 'pp_v1' || !parts[1] || !parts[2]) {
    throw new Error('Invalid token format. Expected pp_v1.<payload>.<signature>.');
  }

  let payload: {
    licenseId?: string;
    organization?: string;
    plan?: string;
    expiresAtUtc?: string;
    gracePeriodDays?: number;
  };
  try {
    const json = Buffer.from(parts[1], 'base64url').toString('utf8');
    payload = JSON.parse(json);
  } catch {
    throw new Error('Invalid license token payload (corrupted Base64Url or JSON).');
  }

  const tier = resolvePlanTier(payload.plan);
  const ent = PLAN_CATALOG[tier];
  const exp = payload.expiresAtUtc ? new Date(payload.expiresAtUtc) : null;
  if (exp && Number.isNaN(exp.getTime())) {
    throw new Error('Invalid expiration timestamp in license token.');
  }

  const now = Date.now();
  const graceDays = typeof payload.gracePeriodDays === 'number' && payload.gracePeriodDays >= 0 ? payload.gracePeriodDays : 7;
  const expired = exp ? exp.getTime() < now : false;
  const graceEnd = exp ? exp.getTime() + graceDays * 86_400_000 : null;
  const inGrace = Boolean(expired && graceEnd !== null && now <= graceEnd);
  const isValid = !expired || inGrace;
  const daysRemaining = exp ? Math.max(0, Math.ceil((exp.getTime() - now) / 86_400_000)) : null;

  return {
    email: cleanEmail,
    token,
    maskedToken: token.length > 20 ? `${token.slice(0, 12)}...${token.slice(-8)}` : token,
    isValid,
    isLicensed: isValid,
    isGracePeriod: inGrace,
    plan: tier,
    displayName: ent.displayName,
    organization: payload.organization || 'Licensed Organization',
    licenseId: payload.licenseId || 'LIC-CUSTOM',
    expiresAtUtc: exp ? `${exp.toISOString().replace('T', ' ').slice(0, 19)} UTC` : 'Perpetual',
    daysRemaining,
    message: !isValid
      ? 'License token and grace period have expired.'
      : inGrace
        ? `License expired; operating within ${graceDays}-day grace period.`
        : `Active ${ent.displayName} license.`,
    entitlements: ent,
  };
}
