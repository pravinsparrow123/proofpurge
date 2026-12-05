import { HomeInteractive } from '@/components/HomeInteractive';

export const dynamic = 'force-dynamic';

export default function HomePage() {
  const jsonLd = {
    '@context': 'https://schema.org',
    '@type': 'SoftwareApplication',
    name: 'ProofPurge',
    applicationCategory: 'DeveloperApplication',
    operatingSystem: 'Windows, Linux, macOS, Docker',
    description:
      'Autonomous zero-downtime database archiving, foreign-key cascade purging, Azure Blob lifecycle management, and cryptographic compliance certification for SQL Server and PostgreSQL.',
    offers: [
      { '@type': 'Offer', name: 'Community', price: '0', priceCurrency: 'USD' },
      { '@type': 'Offer', name: 'Pro', price: '299', priceCurrency: 'USD' },
      { '@type': 'Offer', name: 'Enterprise', price: '999', priceCurrency: 'USD' },
    ],
  };

  return (
    <main>
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: JSON.stringify(jsonLd) }} />
      <HomeInteractive />
    </main>
  );
}
