import type { Locator } from '@playwright/test'

/** Fills the quiz editor of an H&S dialog with three valid questions of two options (the first option is correct). */
export async function fillQuiz(dialog: Locator) {
  for (const n of [1, 2, 3]) {
    await dialog.getByLabel(`Question ${n} text`).fill(`Where is exit ${n}?`)
    await dialog.getByLabel(`Question ${n} option 1`, { exact: true }).fill(`Left ${n}`)
    await dialog.getByLabel(`Question ${n} option 2`, { exact: true }).fill(`Right ${n}`)
  }
}
