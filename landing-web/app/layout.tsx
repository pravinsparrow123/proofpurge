import type { Metadata } from 'next';
import './globals.css';
import { Navbar } from '@/components/Navbar';
import { Footer } from '@/components/Footer';

export const metadata: Metadata = {
  title: {
    default: 'ProofPurge — Zero-Downtime SQL Server & PostgreSQL Archiving, Cascade Purge & GDPR Compliance',
    template: '%s | ProofPurge',
  },
  description:
    'Autonomous database archiving, foreign-key cascade purging, Azure Blob Storage retention, and cryptographic compliance certificates for SQL Server and PostgreSQL.',
  keywords: [
    'database archiving tool',
    'SQL Server data purging',
    'PostgreSQL cascade delete',
    'zero-downtime database cleanup',
    'Apache Parquet database backup',
    'Azure Blob Storage archiving',
    'GDPR Article 17 compliance',
    'India DPDP Act 2023',
    'HIPAA data retention',
    'DBCC CHECKIDENT',
    'PostgreSQL sequence reseed',
    'idempotent database restore',
  ],
  robots: { index: true, follow: true },
  openGraph: {
    type: 'website',
    title: 'ProofPurge — Zero-Downtime Database Archiving, Cascade Purge & Compliance',
    description:
      'Compress old rows to Apache Parquet, delete in zero-lock micro-batches, restore idempotently, and issue GDPR/DPDP/HIPAA audit seals.',
    images: ['/images/hero-bg.jpg'],
  },
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en">
      <body>
        <Navbar />
        {children}
        <Footer />
      </body>
    </html>
  );
}
