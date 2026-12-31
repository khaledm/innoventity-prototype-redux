import { test, expect, type APIRequestContext, type Locator, type Page } from '@playwright/test';

/**
 * Industry taxonomy journeys (007-industry-taxonomy US1-US4), driven through the UI.
 *
 * Accounts and background data are created through the API; everything a user does with the
 * taxonomy (drill-down, search, filter, affiliate, match) happens in the browser, starting
 * from the main navigation. Needs the API on :5073 with the seeded taxonomy, like journey-1.
 */

const API_BASE_URL = 'http://localhost:5073';
const PASSWORD = 'Test123!@#E2E';
const SEMICONDUCTORS_ID = 'IND04-SS01-SC02-SB03';

type ActorType = 'IdeaGenerator' | 'RD' | 'Manufacturing';

const ACTOR_TYPE_LABELS: Record<ActorType, string> = {
  IdeaGenerator: 'Idea Generator',
  RD: 'R&D Organization',
  Manufacturing: 'Manufacturing'
};

const unique = () => `${Date.now()}-${Math.floor(Math.random() * 1_000_000)}`;

async function createActiveAccount(request: APIRequestContext, actorType: ActorType): Promise<string> {
  const email = `e2e-taxonomy-${unique()}@innoventity.dev`;
  const registered = await request.post(`${API_BASE_URL}/auth/register`, {
    data: { email, firstName: 'Taxonomy', lastName: 'Tester', actorType, password: PASSWORD }
  });
  expect(registered.status(), await registered.text()).toBe(201);

  const { activationToken } = await registered.json();
  const activated = await request.post(`${API_BASE_URL}/auth/activate`, { data: { email, token: activationToken } });
  expect(activated.status(), await activated.text()).toBe(200);
  return email;
}

/** Publishes an innovation that targets Semiconductors, and returns its unique title. */
async function publishSemiconductorInnovation(request: APIRequestContext): Promise<string> {
  const email = await createActiveAccount(request, 'IdeaGenerator');
  const login = await request.post(`${API_BASE_URL}/auth/login`, {
    data: { email, actorType: 'IdeaGenerator', password: PASSWORD }
  });
  const headers = { Authorization: `Bearer ${(await login.json()).accessToken}` };
  const title = `Chip Cooler ${unique()}`;

  const created = await request.post(`${API_BASE_URL}/innovations`, {
    headers,
    data: {
      title,
      productType: 'Component',
      researchCategory: 'Engineering',
      researchBackground: 'Micro-channel cooling that keeps dense chips below their thermal limit.',
      hasIPR: false,
      hasRightToUse: true,
      productDescription: 'A cooling layer',
      technologyDescription: 'Etched micro-channels',
      targetBeneficiaries: 'Chip makers',
      relevantMarketSize: 1000,
      potentialMarketSize: 5000,
      targetSubsectorIds: [SEMICONDUCTORS_ID],
      partnersNeeded: ['RD']
    }
  });
  expect(created.status(), await created.text()).toBe(201);

  const { innovationId } = await created.json();
  const submitted = await request.patch(`${API_BASE_URL}/innovations/${innovationId}/submit`, { headers });
  expect(submitted.status(), await submitted.text()).toBe(200);
  return title;
}

async function signIn(page: Page, email: string, actorType: ActorType): Promise<void> {
  await page.goto('/login');
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password').fill(PASSWORD);
  await page.getByLabel('Actor Type').click();
  await page.getByRole('option', { name: ACTOR_TYPE_LABELS[actorType] }).click();
  await page.getByRole('button', { name: 'Log In' }).click();
  await expect(page).toHaveURL(/\/innovations$/);
}

const mainNav = (page: Page): Locator => page.getByRole('navigation', { name: 'Main' });
const picker = (page: Page): Locator => page.locator('app-industry-subsector-picker');

/** Opens the Technology industry and, inside it, the Technology supersector. */
async function drillIntoTechnology(page: Page): Promise<void> {
  const panels = picker(page).getByRole('button', { name: 'Technology', exact: true });
  await panels.first().click();
  await panels.nth(1).click();
}

async function searchSubsector(page: Page, term: string): Promise<void> {
  await picker(page).getByLabel('Search Subsectors by name').fill(term);
}

/** Lists the picker's visible rows and headings whose text spills out, or whose icon is squeezed. */
async function brokenRows(page: Page): Promise<string[]> {
  return picker(page).locator('button, mat-expansion-panel-header').evaluateAll(rows =>
    rows.filter(row => row.checkVisibility({ visibilityProperty: true })).filter(row => {
      const box = row.getBoundingClientRect();
      const icon = row.querySelector('mat-icon')?.getBoundingClientRect();
      const text = document.createTreeWalker(row, NodeFilter.SHOW_TEXT);
      while (text.nextNode()) {
        if (!text.currentNode.textContent?.trim() || text.currentNode.parentElement?.closest('mat-icon')) {
          continue;
        }
        const range = document.createRange();
        range.selectNodeContents(text.currentNode);
        const spills = Array.from(range.getClientRects()).some(line =>
          line.top < box.top - 1 || line.bottom > box.bottom + 1 || line.left < box.left - 1 || line.right > box.right + 1);
        if (spills) {
          return true;
        }
      }
      return icon !== undefined && icon.width < icon.height - 1;
    }).map(row => row.textContent?.trim() ?? ''));
}

test.describe('Industry taxonomy', () => {
  test('an idea owner targets Subsectors by drill-down and by search, then publishes', async ({ page, request }) => {
    const title = `Smart Grid ${unique()}`;
    await signIn(page, await createActiveAccount(request, 'IdeaGenerator'), 'IdeaGenerator');

    await mainNav(page).getByRole('link', { name: 'New Innovation' }).click();
    await page.getByRole('textbox', { name: 'Title' }).fill(title);
    await page.getByRole('textbox', { name: 'Product Type' }).fill('Platform');
    await page.getByRole('textbox', { name: 'Research Background' })
      .fill('Forecasts demand on local networks and shifts flexible load automatically.');
    await page.getByRole('textbox', { name: 'Product Description' }).fill('Load-shifting platform');
    await page.getByRole('textbox', { name: 'Technology Description' }).fill('Forecasting models');
    await page.getByRole('textbox', { name: 'Target Beneficiaries' }).fill('Network operators');
    await page.getByLabel('Relevant Market Size (USD)').fill('1000');
    await page.getByLabel('Potential Market Size (USD)').fill('5000');
    await page.getByLabel('Partners Needed').click();
    await page.getByRole('option', { name: 'Manufacturing' }).click();
    await page.keyboard.press('Escape');

    await test.step('publishing without a target is refused with the reason', async () => {
      await page.getByRole('button', { name: 'Save' }).click();
      await page.getByRole('button', { name: 'Submit for Publication' }).click();
      await expect(page.getByRole('alert')).toContainText('At least one target industry is required');
    });

    await page.getByRole('button', { name: 'Edit Draft' }).click();
    await expect(page.getByRole('textbox', { name: 'Title' })).toHaveValue(title);

    await test.step('pick by drill-down', async () => {
      await drillIntoTechnology(page);
      await picker(page).getByRole('button', { name: 'Software & Computer Services' }).click();
      await picker(page).getByRole('button', { name: 'Software', exact: true }).click();
    });

    await test.step('pick from another industry by search', async () => {
      await searchSubsector(page, 'renewable');
      await picker(page).getByRole('button', { name: /^Renewable Energy Equipment/ }).click();
    });

    await page.getByRole('button', { name: 'Save' }).click();

    const targets = page.locator('section.target-industries');
    await expect(targets).toContainText('Software');
    await expect(targets).toContainText('Renewable Energy Equipment');

    await page.getByRole('button', { name: 'Submit for Publication' }).click();
    await expect(page.getByRole('button', { name: 'Submit for Publication' })).toBeHidden();
    await expect(page.locator('mat-card-subtitle')).toContainText('Published');
  });

  test('discovery filters by branch and by leaf', async ({ page, request }) => {
    const title = await publishSemiconductorInnovation(request);
    await signIn(page, await createActiveAccount(request, 'Manufacturing'), 'Manufacturing');
    const result = page.locator('mat-card-title', { hasText: title });

    await test.step('a whole industry includes the innovation', async () => {
      await page.getByRole('button', { name: 'Filter by Industry' }).click();
      await picker(page).getByRole('button', { name: 'Technology', exact: true }).first().click();
      await picker(page).getByRole('button', { name: 'Filter by all of "Technology"' }).first().click();
      await expect(page.getByText('Showing: Technology')).toBeVisible();
      await expect(result).toBeVisible();
    });

    await test.step('a sibling leaf excludes it', async () => {
      await page.getByRole('button', { name: 'Change Filter' }).click();
      await searchSubsector(page, 'computer hardware');
      await picker(page).getByRole('button', { name: /^Computer Hardware/ }).click();
      await expect(page.getByText('Showing: Computer Hardware')).toBeVisible();
      await expect(result).toBeHidden();
    });

    await test.step('its own leaf includes it', async () => {
      await page.getByRole('button', { name: 'Change Filter' }).click();
      await searchSubsector(page, 'semicond');
      await picker(page).getByRole('button', { name: /^Semiconductors/ }).click();
      await expect(page.getByText('Showing: Semiconductors')).toBeVisible();
      await expect(result).toBeVisible();
    });
  });

  test('an R&D partner declares an affiliation and sees the match at once', async ({ page, request }) => {
    const title = await publishSemiconductorInnovation(request);
    await signIn(page, await createActiveAccount(request, 'RD'), 'RD');

    await mainNav(page).getByRole('link', { name: 'Matching Innovations' }).click();
    await page.getByRole('button', { name: 'Declare Affiliations' }).click();

    await searchSubsector(page, 'semicond');
    await picker(page).getByRole('button', { name: /^Semiconductors/ }).click();
    await page.getByRole('button', { name: 'Save Affiliations' }).click();
    await expect(page.getByText('Affiliations saved.')).toBeVisible();

    await mainNav(page).getByRole('link', { name: 'Matching Innovations' }).click();
    await expect(page.locator('mat-card-title', { hasText: title })).toBeVisible();
  });

  test('long Subsector names and paths stay readable on a phone', async ({ page, request }) => {
    await page.setViewportSize({ width: 375, height: 800 });
    await signIn(page, await createActiveAccount(request, 'IdeaGenerator'), 'IdeaGenerator');
    await page.goto('/innovations/new');

    await test.step('search results', async () => {
      await searchSubsector(page, 'truck');
      await expect(picker(page).getByRole('button', { name: /^Commercial Vehicles & Trucks/ })).toBeVisible();
      expect(await brokenRows(page)).toEqual([]);
    });

    await test.step('drill-down', async () => {
      await searchSubsector(page, '');
      for (const name of ['Industrials', 'Industrial Goods & Services', 'Industrial Engineering']) {
        await picker(page).getByRole('button', { name, exact: true }).click();
      }
      await expect(picker(page).getByRole('button', { name: 'Commercial Vehicles & Trucks' })).toBeVisible();
      expect(await brokenRows(page)).toEqual([]);
    });
  });
});
