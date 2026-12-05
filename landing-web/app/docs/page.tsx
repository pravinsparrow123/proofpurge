import type { Metadata } from 'next';
import { DocsContent } from '@/components/DocsContent';

export const dynamic = 'force-dynamic';

export const metadata: Metadata = {
  title: 'End-to-End Setup Documentation',
  description:
    'Step-by-step setup guide to connect ProofPurge to SQL Server or PostgreSQL, configure permissions, archive to Parquet or Azure Blob Storage, purge safely, and restore.',
};

export default function DocsPage() {
  return (
    <main>
      <DocsContent />
    </main>
  );
}
