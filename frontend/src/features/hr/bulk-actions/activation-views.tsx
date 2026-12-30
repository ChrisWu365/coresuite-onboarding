import { Alert } from '@/components/ui/alert'
import type { ActivationResult } from './activation-api'
import { some } from './bulk-counts'
import { PeopleList } from './people-list'
import { groups, lostText, mailText } from './activation-texts'
import type { Report, Step } from './use-activation-run'

type ListsProps = Readonly<{ people: Report['people']; done: boolean }>

const isOrAre = (count: number) => (count === 1 ? 'is' : 'are')

function Lists({ people, done }: ListsProps) {
  const { before, out, unknown, left, ok } = groups(people)
  const were = (count: number) => (count === 1 ? 'was' : 'were')
  const beforeVerb = done ? were(before.length) : isOrAre(before.length)
  const outHeading = done ? `${some(out.length)} ${were(out.length)} not activated` : `${some(out.length)} will not be activated`
  const okHeading = done ? `Show the ${some(ok.length)} activated` : `Show the ${some(ok.length)}`
  return (
    <>
      <PeopleList heading={`${some(before.length)} ${beforeVerb} already activated`} rows={before} />
      <PeopleList heading={outHeading} rows={out} />
      <PeopleList heading={`Result unknown for ${some(unknown.length)}`} rows={unknown} />
      <PeopleList heading={`${some(left.length)} ${were(left.length)} not tried`} rows={left} />
      <PeopleList heading={okHeading} rows={ok} />
    </>
  )
}

function Review({ result }: Readonly<{ result: ActivationResult }>) {
  const will = Number(result.doneCount)
  const effect =
    will === 1
      ? 'They become an active employee. Their documents, signed agreement and H&S results move to the employee.'
      : 'Each becomes an active employee. Their documents, signed agreements and H&S results move to the employees.'
  return (
    <>
      <strong className="text-foreground">{will ? `${some(will)} will be activated.` : 'There is nobody to activate.'}</strong>
      <p className="text-body">{will ? effect : 'Nothing will be changed.'}</p>
      {will > 0 && <p className="text-body">{mailText(Number(result.emailCount))}</p>}
    </>
  )
}

const activatedCount = (report: Report) => report.people.filter((person) => person.outcome === 'Done').length

// The headlines of the result carry no role of their own: the region around them announces them.
function ResultHeadline({ report }: Readonly<{ report: Report }>) {
  const done = activatedCount(report)
  if (done === 0) return <strong className="text-foreground">Nobody was activated.</strong>
  return (
    <Alert tone="success" role={undefined} title={`${some(done)} ${done === 1 ? 'was' : 'were'} activated.`}>
      {mailText(report.emailCount)}
    </Alert>
  )
}

function LostHeadline({ report }: Readonly<{ report: Report }>) {
  const { ok, unknown } = groups(report.people)
  return (
    <Alert tone="warning" role={undefined} title="We could not confirm the result">
      {lostText(ok.length, unknown.length)}
    </Alert>
  )
}

/** What is announced while the dialog works: it stays in the page, so that what appears in it is read. */
function Announced({ step }: Readonly<{ step: Step }>) {
  return (
    <div role="status" className="flex flex-col gap-1.5 empty:-mt-4">
      {step.name === 'checking' && <p className="text-muted-foreground">Checking…</p>}
      {step.name === 'running' && <strong className="text-foreground">{`${step.done} of ${step.total} done`}</strong>}
      {step.name === 'running' && step.stopping && <span className="sr-only">Stopping…</span>}
      {step.name === 'review' && <Review result={step.result} />}
      {step.name === 'result' && <ResultHeadline report={step.report} />}
      {step.name === 'lost' && <LostHeadline report={step.report} />}
    </div>
  )
}

function ResultView({ report }: Readonly<{ report: Report }>) {
  const done = activatedCount(report)
  // Only when it is true and says something new: nobody is in doubt, and the headline did not say "Nobody".
  const nobodyElse = done > 0 && groups(report.people).unknown.length === 0
  return (
    <>
      {report.end === 'stopped' && (
        <Alert tone="info" title="You stopped the activation">
          The people not tried can be activated later.
        </Alert>
      )}
      {report.end === 'refused' && (
        <Alert tone="danger" title={report.refusal}>
          {nobodyElse ? 'Nobody else was activated.' : undefined}
        </Alert>
      )}
      <Lists people={report.people} done />
      {done > 0 && <p className="text-body">You can give them a site in the employee list.</p>}
    </>
  )
}

function FailedView({ refusal, report }: Readonly<{ refusal?: string; report?: Report }>) {
  if (!report) {
    return (
      <Alert tone="danger" title={refusal ?? 'This did not work'}>
        Nobody was activated. Try again.
      </Alert>
    )
  }
  return (
    <>
      <Alert tone="danger" title={refusal ?? 'We could not check again'}>
        The people below are as before. Try again.
      </Alert>
      <Lists people={report.people} done />
    </>
  )
}

function Running({ done, total }: Readonly<{ done: number; total: number }>) {
  return (
    <>
      <div aria-hidden="true" className="h-1.5 overflow-hidden rounded-full bg-border">
        <div className="h-full bg-accent" style={{ width: `${total ? Math.round((100 * done) / total) : 0}%` }} />
      </div>
      <p className="text-body">Keep this page open until it is finished. Stop ends it after the people in work now.</p>
    </>
  )
}

export function ActivationContent({ step }: Readonly<{ step: Step }>) {
  return (
    <>
      <Announced step={step} />
      {step.name === 'running' && <Running done={step.done} total={step.total} />}
      {step.name === 'review' && (
        <>
          {Number(step.result.doneCount) > 0 && (
            <Alert tone="warning" title="This cannot be undone">
              This check does not look at the documents. Check them on each person’s page before you activate.
            </Alert>
          )}
          <Lists people={step.result.people} done={false} />
        </>
      )}
      {step.name === 'result' && <ResultView report={step.report} />}
      {step.name === 'lost' && <Lists people={step.report.people} done />}
      {step.name === 'failed' && <FailedView refusal={step.refusal} report={step.report} />}
    </>
  )
}
