import { expect, test } from '@playwright/test';

const API = process.env['E2E_API_URL'] ?? 'http://localhost:8080';

/** The number at the start of "1–25 of 268 labels" style text, after "of". */
async function total(page: import('@playwright/test').Page): Promise<number> {
  const text = await page.getByTestId('result-count').innerText();
  const match = /of ([\d,]+)/.exec(text);
  return match ? Number(match[1].replace(/,/g, '')) : 0;
}

test.describe('overview', () => {
  test('says the data is demo data and shows the counts', async ({ page }) => {
    await page.goto('/');
    await expect(page.getByTestId('demo-banner')).toContainText('Demo data');
    await expect(page.getByTestId('stat-labels')).toHaveText(/^[\d,]+$/);
    await expect(page.getByRole('img', { name: /Labels per day/ })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'By carrier' })).toBeVisible();
  });

  test('a shorter period counts no more than a longer one', async ({ page }) => {
    await page.goto('/?days=0');
    const number = async () =>
      Number((await page.getByTestId('stat-labels').innerText()).replace(/,/g, ''));
    await expect(page.getByTestId('stat-labels')).toHaveText(/^[\d,]+$/);
    const all = await number();
    expect(all).toBeGreaterThan(50);

    await page.getByRole('link', { name: '7 days' }).click();
    await expect(page).toHaveURL(/days=7/);
    await expect(page.getByRole('link', { name: '7 days' })).toHaveAttribute(
      'aria-current',
      'true',
    );
    await expect.poll(number).toBeLessThan(all);
  });

  test('a carrier bar leads to that carrier in the list', async ({ page }) => {
    await page.goto('/?days=0');
    await page.getByRole('link', { name: /^UPS/ }).click();
    await expect(page).toHaveURL(/\/labels\?carrier=UPS/);
    await expect(page.locator('select[name=carrier]')).toHaveValue('UPS');
  });
});

test.describe('labels', () => {
  test('filtering by carrier narrows the list and survives a reload', async ({ page }) => {
    await page.goto('/labels');
    await expect(page.getByTestId('labels-table')).toBeVisible();
    const everything = await total(page);

    await page.locator('select[name=carrier]').selectOption('FedEx');
    await expect(page).toHaveURL(/carrier=FedEx/);
    await expect.poll(() => total(page)).toBeLessThan(everything);
    const carriers = await page
      .locator('[data-testid=labels-table] tbody .row-link')
      .allInnerTexts();
    expect(carriers.length).toBeGreaterThan(0);
    expect(new Set(carriers)).toEqual(new Set(['FedEx']));

    await page.reload();
    await expect(page.locator('select[name=carrier]')).toHaveValue('FedEx');
    await expect(page.getByRole('button', { name: 'Clear 1 filter' })).toBeVisible();

    await page.getByRole('button', { name: 'Clear 1 filter' }).click();
    await expect(page).toHaveURL(/\/labels$/);
    await expect.poll(() => total(page)).toBe(everything);
  });

  test('searching a tracking number finds that label', async ({ page }) => {
    await page.goto('/labels?kind=Label');
    const tracking = await page
      .locator('[data-testid=labels-table] tbody .mono')
      .first()
      .innerText();
    expect(tracking).toMatch(/\w{6,}/);

    await page.getByRole('searchbox').fill(tracking);
    await expect(page).toHaveURL(new RegExp(`q=${tracking}`));
    await expect.poll(() => total(page)).toBe(1);
    await expect(page.locator('[data-testid=labels-table] tbody tr')).toHaveCount(1);
    await expect(page.locator('[data-testid=labels-table] tbody .mono')).toHaveText(tracking);
  });

  test('failed labels say why, in the list and on their own page', async ({ page }) => {
    await page.goto('/labels?status=Failed');
    const rows = page.locator('[data-testid=labels-table] tbody tr');
    await expect(rows.first()).toBeVisible();
    for (const row of await rows.all()) await expect(row.locator('.pill')).toHaveText('Failed');

    await rows.first().locator('.row-link').click();
    await expect(page).toHaveURL(/\/labels\/\d+$/);
    await expect(page.getByTestId('label-title')).toBeVisible();
    await expect(page.locator('.notice-bad')).toContainText(/printer|spooler/i);
    await expect(page.locator('.pill-demo')).toHaveText('Demo');
  });

  test('pages forward and back', async ({ page }) => {
    await page.goto('/labels');
    await expect(page.getByTestId('result-count')).toContainText('1–25 of');
    await page.getByRole('link', { name: 'Next' }).click();
    await expect(page).toHaveURL(/page=2/);
    await expect(page.getByTestId('result-count')).toContainText('26–50 of');
    await page.getByRole('link', { name: 'Previous' }).click();
    await expect(page.getByTestId('result-count')).toContainText('1–25 of');
  });

  test('a search with no match says so', async ({ page }) => {
    await page.goto('/labels?q=no-such-label-anywhere');
    await expect(page.getByTestId('empty')).toHaveText('No labels match these filters.');
    await expect(page.getByTestId('result-count')).toHaveText('0 labels');
  });

  test('shipping labels show their stored preview image', async ({ page }) => {
    await page.goto('/labels?kind=Label');
    const image = page.locator('[data-testid=labels-table] tbody img.thumb').first();
    await expect(image).toBeVisible();
    await expect
      .poll(() => image.evaluate((img: HTMLImageElement) => img.complete && img.naturalWidth))
      .toBeGreaterThan(0);
  });
});

test.describe('jobs', () => {
  test('a job opens to its labels, and a label leads back to its job', async ({ page }) => {
    await page.goto('/jobs');
    const first = page.locator('[data-testid=jobs-table] tbody .row-link').first();
    const name = await first.innerText();
    await first.click();
    await expect(page.getByTestId('job-title')).toHaveText(name);

    await page.locator('.cards .card').first().click();
    await expect(page).toHaveURL(/\/labels\/\d+$/);
    await page.getByRole('link', { name }).click();
    await expect(page.getByTestId('job-title')).toHaveText(name);
  });

  test('filters by status', async ({ page }) => {
    await page.goto('/jobs');
    await expect(page.getByTestId('jobs-table')).toBeVisible();
    await page.locator('select[name=status]').selectOption('PartiallyFailed');
    await expect(page).toHaveURL(/status=PartiallyFailed/);
    const pills = page.locator('[data-testid=jobs-table] tbody .pill');
    await expect(pills.first()).toHaveText('Partly failed');
    for (const text of await pills.allInnerTexts()) expect(text).toBe('Partly failed');
  });
});

test.describe('printers', () => {
  test('lists the printers and links to what each printed', async ({ page }) => {
    await page.goto('/printers');
    const cards = page.locator('[data-testid=printers] .card');
    await expect(cards).toHaveCount(3);
    const name = await cards.first().locator('strong').innerText();
    await cards.first().click();
    await expect(page).toHaveURL(/\/labels\?printerId=\d+/);
    await expect(page.getByTestId('labels-table')).toBeVisible();
    const printers = await page
      .locator('[data-testid=labels-table] tbody td:nth-child(4)')
      .allInnerTexts();
    expect(printers.length).toBeGreaterThan(0);
    for (const cell of printers) expect(cell).toContain(name);
  });
});

test.describe('when the server is unwell', () => {
  test('a failed load offers another try, and the try works', async ({ page }) => {
    await page.route(`${API}/api/labels?**`, (route) => route.fulfill({ status: 500, body: '' }));
    await page.goto('/labels');
    await expect(page.getByRole('alert')).toContainText('answered with an error (500)');

    await page.unroute(`${API}/api/labels?**`);
    await page.getByRole('button', { name: 'Try again' }).click();
    await expect(page.getByTestId('labels-table')).toBeVisible();
    await expect(page.getByRole('alert')).toHaveCount(0);
  });

  test('a server that is still starting is retried without the reader doing anything', async ({
    page,
  }) => {
    let calls = 0;
    await page.route(`${API}/api/printers`, (route) =>
      ++calls === 1 ? route.fulfill({ status: 503, body: '' }) : route.continue(),
    );
    await page.goto('/printers');
    await expect(page.locator('[data-testid=printers] .card')).toHaveCount(3);
    expect(calls).toBe(2);
  });

  test('an unknown record is a plain not-found', async ({ page }) => {
    await page.goto('/labels/999999999');
    await expect(page.getByRole('alert')).toContainText('not in the history');
  });

  test('an unknown address offers the way home', async ({ page }) => {
    await page.goto('/nowhere');
    await expect(page.getByRole('heading', { name: 'Nothing at this address' })).toBeVisible();
  });
});
