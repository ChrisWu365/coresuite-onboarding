import { fireEvent, screen } from '@testing-library/react'
import { detailId, detailOf, serveDetail } from '@/test/candidates'
import { renderApp } from '@/test/render-app'
import type { CandidateStatus } from '@/features/hr/candidates/candidates-api'

export async function open(status: CandidateStatus, write?: Parameters<typeof serveDetail>[1], convertedEmployeeId: string | null = null) {
  const api = serveDetail(detailOf({ status, convertedEmployeeId }), write)
  renderApp(`/app/candidates/${detailId}`)
  await screen.findByRole('heading', { name: 'Ada Lovelace' })
  return api
}

export const click = (name: string) => fireEvent.click(screen.getByRole('button', { name }))
