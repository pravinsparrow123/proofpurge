import { test, expect } from '@playwright/test';

test.describe('ProofPurge Guided Wizard E2E Demo', () => {
  test('walks through Help Modal -> Policies Modal -> Rules Modal -> 5-Step Purge Wizard -> Certify -> Restore All', async ({ page }) => {
    await page.goto('/');
    await expect(page.getByRole('heading', { name: 'ProofPurge Cockpit' })).toBeVisible();
    await expect(page.getByTestId('driver-badge')).toHaveText('SQLSERVER');

    // 1. Help Popup Modal
    await page.getByTestId('btn-help').click();
    await expect(page.getByTestId('help-modal')).toBeVisible();
    await expect(page.getByTestId('help-modal')).toContainText('How to Use ProofPurge');
    await page.getByTestId('btn-close-help').click();
    await expect(page.getByTestId('help-modal')).toBeHidden();

    // 2. All Policies Popup Modal
    await page.getByTestId('btn-policies-modal').click();
    await expect(page.getByTestId('policies-modal')).toBeVisible();
    await expect(page.getByTestId('policies-table-body')).toContainText('purge_inactive_accounts_and_orders');
    await page.getByTestId('btn-close-policies').click();
    await expect(page.getByTestId('policies-modal')).toBeHidden();

    // 3. Configure Rules Modal (Cascading Root Table -> Date Column dropdowns)
    await page.getByTestId('btn-toggle-setup').click();
    await expect(page.getByTestId('setup-section')).toBeVisible();
    await expect(page.getByTestId('cfg-root')).toHaveValue('Accounts');
    await expect(page.getByTestId('cfg-datecol')).toHaveValue('LastActivityDate');
    await expect(page.getByTestId('cfg-cascade-preview')).toContainText('Orders (AccountId → Accounts)');

    await page.getByTestId('cfg-root').selectOption('Orders');
    await expect(page.getByTestId('cfg-datecol')).toHaveValue('CreatedAt');
    await page.getByTestId('cfg-root').selectOption('Accounts');
    await page.getByTestId('cfg-datecol').selectOption('LastActivityDate');
    await page.getByTestId('btn-save-config').click();
    await expect(page.getByTestId('config-save-msg')).toContainText('saved successfully');
    await page.getByTestId('btn-close-setup').click();

    // 4. Wizard Step 1: Scan & Preview
    await page.getByTestId('btn-scan').click();
    await expect(page.getByTestId('scan-section')).toBeVisible({ timeout: 20_000 });
    await expect(page.getByTestId('dag-flow')).toContainText('Accounts (Root)');
    await expect(page.getByTestId('scan-warnings')).toContainText('AuditLogs.AccountId');
    await page.getByTestId('btn-next-1').click();

    // 5. Wizard Step 2: Archive Backup
    await expect(page.getByTestId('wizard-step-2')).toBeVisible();
    await page.getByTestId('btn-archive').click();
    await expect(page.getByTestId('archive-section')).toBeVisible({ timeout: 30_000 });
    await expect(page.getByTestId('archive-table-body')).toContainText('.parquet');
    await page.getByTestId('btn-next-2').click();

    // 6. Wizard Step 3: Dry-Run Test
    await expect(page.getByTestId('wizard-step-3')).toBeVisible();
    await page.getByTestId('btn-dry-run').click();
    await expect(page.getByTestId('dryrun-section')).toBeVisible({ timeout: 20_000 });
    await expect(page.getByTestId('dryrun-summary')).toContainText('DRY-RUN completed');
    await page.getByTestId('btn-next-3').click();

    // 7. Wizard Step 4: Live Safe Purge
    await expect(page.getByTestId('wizard-step-4')).toBeVisible();
    await page.getByTestId('btn-live-purge').click();
    await expect(page.getByTestId('purge-section')).toBeVisible({ timeout: 60_000 });
    await expect(page.getByTestId('purge-summary')).toContainText('LIVE PURGE completed', { timeout: 60_000 });
    await page.getByTestId('btn-next-4').click();

    // 8. Wizard Step 5: Certify, Verify & 1-Click Restore All Deleted Data
    await expect(page.getByTestId('wizard-step-5')).toBeVisible();
    await page.getByTestId('btn-certify').click();
    await expect(page.getByTestId('cert-section')).toBeVisible({ timeout: 20_000 });
    await expect(page.getByTestId('cert-id')).toContainText('CERT-');
    await expect(page.getByTestId('btn-download-pdf')).toBeVisible();

    await page.getByTestId('btn-verify').click();
    await expect(page.getByTestId('verify-status-box')).toContainText('AUTHENTIC & INTACT', { timeout: 20_000 });

    await expect(page.getByTestId('restore-table-body')).toContainText('Root Parent');
    await expect(page.getByTestId('restore-table-body')).toContainText('Child of Accounts');

    await page.getByTestId('btn-restore-all').click();
    await expect(page.getByTestId('restore-status-box')).toContainText('Restored 20,000 deleted rows', { timeout: 30_000 });
  });
});
