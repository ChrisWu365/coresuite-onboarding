import { Link } from '@tanstack/react-router'
import { CircleCheck } from 'lucide-react'
import type { ReactNode } from 'react'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import type { ImportResult } from './employee-import-api'
import { focusOnMount } from './focus'
import { people } from './preview-format'

function savedText({ skipped, sitesCreated }: ImportResult): string {
  const count = Number(skipped)
  const skippedText = count ? `${count} skipped, because they are already in CoreSuite or have left.` : 'Nobody was skipped.'
  if (sitesCreated.length === 0) return `${skippedText} No new site.`
  return `${skippedText} New ${sitesCreated.length === 1 ? 'site' : 'sites'}: ${sitesCreated.join(', ')}.`
}

const linkClass = 'font-semibold text-accent hover:underline'

function Todo({ label, children }: Readonly<{ label: string; children: ReactNode }>) {
  return (
    <li>
      <strong>{label}:</strong> {children}
    </li>
  )
}

/** Step 3: what was saved, and what the import leaves for HR to do (AC-54.27). */
export function ImportDone({ result }: Readonly<{ result: ImportResult }>) {
  const canOpenHs = useCan('hs.read')
  const canOpenEmployees = useCan('employees.read')
  const canOpenSites = useCan('sites.read')
  return (
    <>
      <div
        ref={focusOnMount}
        tabIndex={-1}
        data-outcome
        role="status"
        className="flex flex-wrap items-center gap-3 rounded-card border border-success-border bg-success-soft px-4 py-3"
      >
        <CircleCheck aria-hidden="true" className="size-[18px] text-success" />
        <div className="min-w-0 flex-1 basis-64">
          <p className="font-semibold text-foreground">{`${people(result.imported)} imported`}</p>
          <p className="text-[13px] text-body">{savedText(result)}</p>
        </div>
        <Button asChild size="sm">
          <Link to="/app/employees">Open employees</Link>
        </Button>
      </div>
      <Card>
        <CardHeader title="What is still to do" />
        <CardContent>
          <ul className="list-disc space-y-1.5 pl-5 text-sm text-body">
            <Todo label="Many people at once">
              sites and H&amp;S documents can be given to many people at once in the employee list.{' '}
              {canOpenEmployees && (
                <Link to="/app/employees" className={linkClass}>
                  Select people in the employee list
                </Link>
              )}
            </Todo>
            <Todo label="H&S documents">
              none was assigned, and the dashboard reminds you until everyone has the mandatory ones. Open a document and assign it to
              everyone; that sends the emails with the link.{' '}
              {canOpenHs && (
                <Link to="/app/hs-documents" className={linkClass}>
                  Go to H&amp;S documents
                </Link>
              )}
            </Todo>
            <Todo label="Agreements">none is recorded. Keep your signed copies: the law asks for them.</Todo>
            <Todo label="Right to work">
              none is recorded. The dashboard lists these people until you enter it on their page. CoreSuite can warn you about a visa
              only when its expiry date is entered.{' '}
              {canOpenEmployees && (
                <Link to="/app/employees" search={{ task: 'right-to-work-missing' }} className={linkClass}>
                  See who is missing
                </Link>
              )}
            </Todo>
            {result.sitesCreated.length > 0 && (
              <Todo label="New sites">
                add their addresses.{' '}
                {canOpenSites && (
                  <Link to="/app/sites" className={linkClass}>
                    Go to sites
                  </Link>
                )}
              </Todo>
            )}
          </ul>
        </CardContent>
      </Card>
    </>
  )
}
