import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'

/** AC-60.1, AC-60.2: the way into the deletion; the first company of the installation is not offered it. */
export function DeleteCompanyCard({ canBeDeleted, onDelete }: Readonly<{ canBeDeleted: boolean; onDelete: () => void }>) {
  return (
    <Card>
      <CardHeader title="Delete this company" />
      <CardContent className="flex flex-col items-start gap-3">
        {canBeDeleted ? (
          <>
            <p>
              For a company that has left. Its members can no longer work in CoreSuite; for 90 days its owners can still export the data, and you can cancel. Then
              everything is deleted for good.
            </p>
            <Button variant="danger" onClick={onDelete}>
              Delete company
            </Button>
          </>
        ) : (
          <p>The first company of this installation cannot be deleted.</p>
        )}
      </CardContent>
    </Card>
  )
}
