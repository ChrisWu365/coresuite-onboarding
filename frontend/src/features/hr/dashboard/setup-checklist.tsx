import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Check } from 'lucide-react'
import { setupStatusKey } from '@/api/query-keys'
import { getSetupStatus } from '@/api/setup-status-api'
import { useCan } from '@/components/layout/use-can'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardHeader } from '@/components/ui/card'
import { LoadError } from '@/components/ui/load-error'

const title = 'Set up your company'

type Step = Readonly<{
  show: boolean
  done: boolean | null | undefined
  title: string
  why: string
  action: string | undefined
  /** Route literals, so a page that does not exist fails the type check. */
  to: '/app/contracts' | '/app/hs-documents' | '/app/sites' | '/app/candidates'
}>

/**
 * AC-48.1 to 48.5: what a new company still has to set up. A member sees only the steps they may carry out, picked by
 * permission and never by which values came back: `candidates.manage` alone also reads the template and H&S answers.
 */
export function SetupChecklist() {
  const canTemplates = useCan('contract_templates.manage')
  const canHs = useCan('hs.manage')
  const canSites = useCan('sites.manage')
  const canInvite = useCan('candidates.manage')
  const enabled = canTemplates || canHs || canSites || canInvite
  const status = useQuery({ queryKey: setupStatusKey, queryFn: getSetupStatus, enabled })

  if (!enabled || status.isPending) return null
  if (status.isError) {
    return (
      <Card aria-label={title}>
        <CardHeader title={title} />
        <div className="p-5">
          <LoadError message="Could not load the set-up steps." onRetry={() => void status.refetch()} />
        </div>
      </Card>
    )
  }

  const data = status.data
  // AC-48.3: an invitation is refused without a template, so the last step cannot be opened before there is one.
  const held = data.firstCandidate !== true && data.contractTemplate === false
  const heldWhy = canTemplates
    ? 'Add a contract template first: without one nobody can be invited.'
    : 'A contract template is needed first. An owner or admin can add it.'
  const all: readonly Step[] = [
    { show: canTemplates, done: data.contractTemplate, title: 'Add a contract template', why: 'Every candidate signs an agreement made from it.', action: 'Go to contract templates', to: '/app/contracts' },
    { show: canHs, done: data.mandatoryHsDocument, title: 'Add a mandatory H&S document', why: 'Candidates read it and answer its questions before they start.', action: 'Go to H&S documents', to: '/app/hs-documents' },
    { show: canSites, done: data.site, title: 'Add a site', why: 'Employees are assigned to the places where they work.', action: 'Go to sites', to: '/app/sites' },
    { show: canInvite, done: data.firstCandidate, title: 'Invite your first candidate', why: held ? heldWhy : 'They fill in their details and sign through a link.', action: held ? undefined : 'Go to candidates', to: '/app/candidates' },
  ]
  const steps = all.filter((step) => step.show)
  const done = steps.filter((step) => step.done === true).length
  if (done === steps.length) return null

  return (
    <Card aria-label={title}>
      <CardHeader title={title} actions={<span className="text-sm text-muted-foreground">{`${done} of ${steps.length} done`}</span>} />
      <ol>
        {steps.map((step, index) => (
          <li key={step.title} className="flex flex-wrap items-center gap-x-3 gap-y-2 border-t border-divider px-5 py-3">
            <span aria-hidden="true" className="flex size-7 shrink-0 items-center justify-center rounded-full border border-border text-[13px] font-semibold text-muted-foreground">
              {step.done ? <Check className="size-3.5" /> : index + 1}
            </span>
            <span className="min-w-0 flex-[1_1_280px]">
              <span className="block font-semibold">{step.title}</span>
              <span className="block text-[13px] text-muted-foreground">{step.why}</span>
            </span>
            {step.done === true && <Badge tone="success">Done</Badge>}
            {step.done !== true && step.action && (
              <Button asChild variant="secondary" size="sm">
                <Link to={step.to}>{step.action}</Link>
              </Button>
            )}
          </li>
        ))}
      </ol>
    </Card>
  )
}
