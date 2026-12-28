import { expect, type APIRequestContext, type APIResponse, type Page } from '@playwright/test'
import { completeSteps, fillNewCandidate, publishContractTemplate } from './candidate'

type Worker = { name: string; email: string; role: string }

/** The candidate's legal name used by `completeSteps`: a typed signature must equal it. */
const legalName = 'Ada Lovelace'

const must = async (call: Promise<APIResponse>, what: string) => {
  const response = await call
  expect(response.ok(), `${what} failed with ${response.status()}: ${await response.text()}`).toBe(true)
  return response
}

/** The signed-in admin's access token, read from the session storage of the page (oidc-client-ts keeps the user there). */
async function adminToken(page: Page): Promise<string> {
  const token = await page.evaluate(() => {
    const key = Object.keys(sessionStorage).find((name) => name.startsWith('oidc.user:'))
    return key ? (JSON.parse(sessionStorage.getItem(key)!) as { access_token?: string }).access_token : undefined
  })
  expect(token, 'the admin page has no access token').toBeTruthy()
  return token!
}

/** Bearer token and work company of the signed-in admin, the way the app sends them: the company is the first of GET /api/admin/me. */
async function adminHeaders(page: Page): Promise<Record<string, string>> {
  const Authorization = `Bearer ${await adminToken(page)}`
  const me = await must(page.request.get('/api/admin/me', { headers: { Authorization } }), 'read the admin')
  const { tenants } = (await me.json()) as { tenants: { id: string }[] }
  expect(tenants.length, 'the admin belongs to no company').toBeGreaterThan(0)
  return { Authorization, 'X-Tenant-Id': tenants[0].id }
}

const signature = { drawnSignaturePng: null, typedSignature: legalName }

/** The candidate side through the public API up to the signed agreement: details, submit, sign (review off). */
export async function signAgreement(request: APIRequestContext, token: string) {
  const base = `/api/public/candidates/${token}`
  await completeSteps(request, token)
  // With review off the submit generates the agreement through the converter, which can take a few seconds.
  await must(request.post(`${base}/submit`, { timeout: 90_000 }), 'submit')
  await must(request.post(`${base}/agreement/sign`, { data: { consent: true, ...signature }, timeout: 60_000 }), 'sign the agreement')
}

/** The candidate side through the public API: up to the signed agreement, pass every H&S quiz, sign the declaration. */
async function finishPortal(request: APIRequestContext, token: string) {
  const base = `/api/public/candidates/${token}`
  await signAgreement(request, token)
  const induction = (await (await must(request.get(`${base}/induction`), 'read the induction')).json()) as {
    items: { versionId: string; hasQuiz: boolean; questions: unknown[] }[]
  }
  // Leftover mandatory documents of other specs are locked too; their quizzes have the first option correct (e2e/support/hs-quiz.ts).
  for (const item of induction.items) {
    if (item.hasQuiz) {
      await must(request.post(`${base}/induction/${item.versionId}/quiz`, { data: { answers: item.questions.map(() => 0) } }), 'answer a quiz')
    } else {
      await must(request.post(`${base}/induction/${item.versionId}/read`), 'confirm a read')
    }
  }
  await must(request.post(`${base}/induction/sign`, { data: { declarationAccepted: true, ...signature }, timeout: 60_000 }), 'sign the declaration')
}

/**
 * Invites a candidate (review off), lets them finish the whole portal through the public API and ends on the candidate page
 * in `ReadyForActivation`. The page must be signed in as the admin. Returns the candidate id.
 */
export async function reachReadyForActivation(page: Page, request: APIRequestContext, worker: Worker): Promise<string> {
  await publishContractTemplate(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Candidates' }).click()
  await page.getByRole('button', { name: 'New candidate' }).click()
  const createSheet = page.getByRole('dialog', { name: 'New candidate' })
  await fillNewCandidate(createSheet, worker)
  await createSheet.getByRole('button', { name: 'Create candidate' }).click()
  const createdSheet = page.getByRole('dialog', { name: 'Candidate created' })
  const link = createdSheet.getByLabel('Submission link')
  await expect(link).toBeVisible()
  const token = new URL(await link.inputValue()).pathname.split('/').pop()!
  await createdSheet.getByRole('button', { name: 'Done' }).click()
  await page.getByRole('link', { name: worker.name }).click()
  await expect(page.getByRole('heading', { name: worker.name })).toBeVisible()
  const candidateId = page.url().split('/').pop()!

  await finishPortal(request, token)
  await page.reload()
  await expect(page.locator('h1 + span')).toHaveText('Ready for activation')
  return candidateId
}

/**
 * The shortcut every other spec uses to get an `Active` employee: the portal through the public API, then the admin activation
 * through the admin API (the UI flow has its own spec, `activation.spec.ts`). Ends on the employee page. Returns the employee id.
 */
export async function onboardWorker(page: Page, request: APIRequestContext, worker: Worker): Promise<string> {
  const candidateId = await reachReadyForActivation(page, request, worker)
  const headers = await adminHeaders(page)
  const response = await must(page.request.post(`/api/admin/candidates/${candidateId}/activate`, { headers }), 'activate the worker')
  const employee = (await response.json()) as { id: string }
  await page.goto(`/app/employees/${employee.id}`)
  await expect(page.getByRole('heading', { name: worker.name })).toBeVisible()
  return employee.id
}
