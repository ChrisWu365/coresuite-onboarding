import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { sitesQueryKey } from '@/api/query-keys'
import { failureMessage } from '@/api/api-field-error'
import { SiteApiError } from '@/api/site-api-error'
import type { Site } from '@/api/sites-list-api'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Textarea } from '@/components/ui/textarea'
import { saveSite } from './sites-api'

// Mirrors the server rules (name required, max 200; address optional, max 500; both trimmed) for instant
// feedback. The server stays the authority: its 400/409 answers are mapped onto the fields below.
const schema = z.object({
  name: z.string().trim().min(1, 'Name is required.').max(200, 'Name must be 200 characters or fewer.'),
  address: z.string().trim().max(500, 'Address must be 500 characters or fewer.'),
})
type FormValues = z.infer<typeof schema>
const fields = ['name', 'address'] as const

type Props = Readonly<{
  open: boolean
  /** The site being edited; `undefined` creates a new one. */
  site: Site | undefined
  onClose: () => void
}>

export function SiteFormSheet({ open, site, onClose }: Props) {
  return (
    <Sheet open={open} onOpenChange={(next) => !next && onClose()}>
      <SheetContent>
        <SheetHeader>
          <SheetTitle>{site ? 'Edit site' : 'New site'}</SheetTitle>
          <SheetDescription>
            {site ? 'Change the name or address of this site.' : 'Add a workplace that employees can be assigned to.'}
          </SheetDescription>
        </SheetHeader>
        {/* Mounted only while the sheet is open, so every opening starts from fresh default values. */}
        <SiteForm site={site} onClose={onClose} />
      </SheetContent>
    </Sheet>
  )
}

function SiteForm({ site, onClose }: Readonly<Pick<Props, 'site' | 'onClose'>>) {
  const queryClient = useQueryClient()
  const form = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: { name: site?.name ?? '', address: site?.address ?? '' },
  })
  const { errors, isSubmitting } = form.formState

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      await saveSite(site?.id, values)
    } catch (error) {
      const fieldErrors = error instanceof SiteApiError ? error.fieldErrors : {}
      const rejected = fields.filter((field) => fieldErrors[field]?.[0])
      for (const field of rejected) {
        form.setError(field, { message: fieldErrors[field]![0] })
      }
      if (rejected.length === 0) {
        form.setError('root', { message: failureMessage(error, 'Could not save the site. Please try again.') })
      }
      return
    }
    await queryClient.invalidateQueries({ queryKey: sitesQueryKey })
    onClose()
  })

  return (
    <form onSubmit={(event) => void onSubmit(event)} noValidate className="flex flex-1 flex-col">
      <div className="flex flex-col gap-4 px-4">
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="site-name">Name</Label>
          <Input
            id="site-name"
            maxLength={200}
            aria-invalid={!!errors.name}
            aria-describedby={errors.name ? 'site-name-error' : undefined}
            {...form.register('name')}
          />
          {errors.name && (
            <p id="site-name-error" role="alert" className="text-xs text-danger">
              {errors.name.message}
            </p>
          )}
        </div>
        <div className="flex flex-col gap-1.5">
          <Label htmlFor="site-address">Address</Label>
          <Textarea
            id="site-address"
            rows={3}
            maxLength={500}
            aria-invalid={!!errors.address}
            aria-describedby={errors.address ? 'site-address-error' : undefined}
            {...form.register('address')}
          />
          {errors.address && (
            <p id="site-address-error" role="alert" className="text-xs text-danger">
              {errors.address.message}
            </p>
          )}
        </div>
        {errors.root && (
          <p role="alert" className="text-sm text-danger">
            {errors.root.message}
          </p>
        )}
      </div>
      <SheetFooter>
        <Button type="submit" disabled={isSubmitting}>
          {site ? 'Save changes' : 'Create site'}
        </Button>
        <Button type="button" variant="secondary" onClick={onClose}>
          Cancel
        </Button>
      </SheetFooter>
    </form>
  )
}
