import type { Page } from '@playwright/test'

/** The History panel shows the latest three events; "Show all <n> events" reveals the rest (a short history has no button). */
export async function showAllHistory(page: Page) {
  const showAll = page.getByRole('button', { name: /^Show all \d+ events$/ })
  if ((await showAll.count()) > 0) await showAll.click()
}
