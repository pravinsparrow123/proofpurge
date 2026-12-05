import type { Metadata } from 'next';
import { PricingSection } from '@/components/PricingSection';

export const dynamic = 'force-dynamic';

export const metadata: Metadata = {
  title: 'Pricing & Plan Limits',
  description:
    'Compare ProofPurge Community ($0), Pro ($299/mo), and Enterprise ($999/mo) tiers for SQL Server, PostgreSQL, Azure Blob Storage, and remote Web Cockpit access.',
};

export default function PricingPage() {
  return (
    <main style={{ paddingTop: '48px' }}>
      <PricingSection />
    </main>
  );
}
