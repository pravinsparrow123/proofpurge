import type { Metadata } from 'next';
import { InstallationGuide } from '@/components/InstallationGuide';

export const dynamic = 'force-dynamic';

export const metadata: Metadata = {
  title: 'Installation & Downloads (Windows, Linux, macOS, Docker)',
  description:
    'Install ProofPurge via WinGet, signed Windows .msi, PowerShell, Linux .deb/.rpm, Homebrew, or multi-arch Docker container with SHA-256 verification.',
};

export default function InstallationPage() {
  return (
    <main>
      <InstallationGuide />
    </main>
  );
}
