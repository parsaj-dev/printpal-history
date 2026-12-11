import { test } from '@playwright/test';

// Not a test: takes the pictures the README uses, from the running app.
//   npm run screenshots
const OUT = '../docs/screenshots';

test.use({ viewport: { width: 1280, height: 860 }, colorScheme: 'light' });

test('screenshots', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('img', { name: /Labels per day/ }).waitFor();
  await page.screenshot({ path: `${OUT}/overview.png`, fullPage: true });

  await page.goto('/labels?carrier=UPS');
  await page.locator('[data-testid=labels-table] img.thumb').first().waitFor();
  await page.waitForLoadState('networkidle');
  await page.screenshot({ path: `${OUT}/labels.png` });

  await page.locator('[data-testid=labels-table] tbody .row-link').first().click();
  await page.getByTestId('label-title').waitFor();
  await page.waitForLoadState('networkidle');
  await page.screenshot({ path: `${OUT}/label.png` });

  await page.goto('/jobs?status=PartiallyFailed');
  await page.locator('[data-testid=jobs-table] tbody .row-link').first().click();
  await page.getByTestId('job-title').waitFor();
  await page.waitForLoadState('networkidle');
  await page.screenshot({ path: `${OUT}/job.png` });
});
