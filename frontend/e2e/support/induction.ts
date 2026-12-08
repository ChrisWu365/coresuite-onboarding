import { expect, type Locator, type Page } from '@playwright/test'

/** Draws a signature on the pad of the page with mouse moves. */
export async function drawSignature(page: Page) {
  const pad = page.getByLabel('Signature drawing area')
  await pad.scrollIntoViewIfNeeded()
  const box = (await pad.boundingBox())!
  await page.mouse.move(box.x + 20, box.y + box.height / 2)
  await page.mouse.down()
  await page.mouse.move(box.x + box.width / 3, box.y + 20, { steps: 8 })
  await page.mouse.move(box.x + (2 * box.width) / 3, box.y + box.height - 20, { steps: 8 })
  await page.mouse.move(box.x + box.width - 20, box.y + box.height / 2, { steps: 8 })
  await page.mouse.up()
}

/**
 * Scrolls a document of step 3 to its last page. A document the viewer cannot render (the tiny PDFs other specs upload)
 * unlocks its quiz at once, so there is nothing to scroll for it.
 */
export async function scrollToEnd(region: Locator) {
  const pages = region.getByRole('group', { name: / pages$/ })
  await expect(pages.or(region.getByText(/We could not show the document/))).toBeVisible({ timeout: 30_000 })
  if ((await pages.count()) > 0) await pages.evaluate('(element) => { element.scrollTop = element.scrollHeight }')
}

/** Answers every question of a document's quiz with its first option (the one `fillQuiz` makes correct) and submits. */
export async function answerFirstOptions(region: Locator) {
  for (const fieldset of await region.locator('fieldset').all()) await fieldset.getByRole('radio').first().check()
  await region.getByRole('button', { name: 'Submit answers' }).click()
}

/** Completes every document of step 3 except `skip`: leftover mandatory documents of other specs are locked to the candidate too. */
export async function completeOtherDocuments(page: Page, skip: string) {
  const sections = page.locator('section[aria-label]').filter({ has: page.getByRole('button', { name: 'Download document' }) })
  for (const region of await sections.all()) {
    if ((await region.getAttribute('aria-label')) === skip) continue
    await scrollToEnd(region)
    if ((await region.getByRole('button', { name: 'I have read this document' }).count()) > 0) {
      await region.getByRole('button', { name: 'I have read this document' }).click()
    } else {
      await answerFirstOptions(region)
    }
    // Coupled to `fillQuiz` (e2e/support/hs-quiz.ts): a quiz whose correct options are not the first ones stays unpassed here.
    const title = await region.getAttribute('aria-label')
    await expect(region.getByText('Completed', { exact: true }), `"${title}" is still not completed: its quiz must have the first option correct for completeOtherDocuments`).toBeVisible()
  }
}
