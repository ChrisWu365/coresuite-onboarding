import { ActivationQueuePanel } from './activation-queue-panel'
import { ActivityPanel } from './activity-panel'
import { ReviewQueuePanel } from './review-queue-panel'
import { SiteHeadcountPanel } from './site-headcount-panel'

/** The admin home page: four independent panels, so one failing endpoint never blanks the others. */
export function DashboardPage() {
  return (
    <>
      <h1 className="text-xl font-semibold">Dashboard</h1>
      <div className="grid gap-6 md:grid-cols-2">
        <ReviewQueuePanel />
        <ActivationQueuePanel />
        <SiteHeadcountPanel />
        <ActivityPanel />
      </div>
    </>
  )
}
