import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { emailTemplateDetailKey, emailTemplatesQueryKey } from '@/api/query-keys'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import { showServerErrors } from '@/features/hr/shared/show-server-errors'
import { ConfirmDialog } from '@/features/hr/shared/confirm-dialog'
import { useUnsaved } from '@/components/unsaved/use-unsaved'
import { PlaceholderChips } from './placeholder-chips'
import {
  previewEmailTemplate,
  resetEmailTemplate,
  saveEmailTemplate,
  sendTestEmail,
  type EmailTemplate,
  type EmailTemplatePreview,
} from './email-templates-api'
import { TemplatePreview } from './template-preview'

// Mirrors the server rules for instant feedback (subject 1-200 except the default layout, body 1-10,000).
// The server stays the authority: it also checks the placeholders and answers 400 / 409.
const schema = (hasSubject: boolean) =>
  z.object({
    subject: hasSubject
      ? z.string().trim().min(1, 'The subject is required.').max(200, 'The subject must be 200 characters or fewer.')
      : z.string(),
    body: z.string().trim().min(1, 'The body is required.').max(10000, 'The body must be 10,000 characters or fewer.'),
  })
type FormValues = z.infer<ReturnType<typeof schema>>
const fields = ['subject', 'body'] as const
const staleMessage = 'This template was changed by someone else. Reload it to see their version, then apply your edit again.'

const valuesOf = (template: EmailTemplate): FormValues => ({ subject: template.subject ?? '', body: template.body })

type Props = Readonly<{ template: EmailTemplate; reload: () => Promise<EmailTemplate | undefined> }>

export function EmailTemplateForm({ template, reload }: Props) {
  const queryClient = useQueryClient()
  const hasSubject = template.subject !== null
  // AC-31.15 / AC-31.17: a member who may only read sees the wording, read-only, with none of its actions.
  const canManage = useCan('emails.manage')
  const form = useForm<FormValues>({ resolver: zodResolver(schema(hasSubject)), defaultValues: valuesOf(template) })
  const { errors, isSubmitting, isDirty } = form.formState
  // AC-48.17: a reader has nothing to lose. Preview and the test email leave the form changed.
  const requestDiscard = useUnsaved(canManage && isDirty)
  const [preview, setPreview] = useState<EmailTemplatePreview>()
  const [stale, setStale] = useState(false)
  const [notice, setNotice] = useState<string>()
  const [dialog, setDialog] = useState<'test' | 'reset'>()

  // A preview describes the text it was rendered from: any edit makes it stale, so drop it.
  const dropPreview = { onChange: () => setPreview(undefined) }

  const draftOf = (values: FormValues) => ({ subject: hasSubject ? values.subject.trim() : null, body: values.body })
  const store = (saved: EmailTemplate) => {
    queryClient.setQueryData(emailTemplateDetailKey(saved.key), saved)
    void queryClient.invalidateQueries({ queryKey: emailTemplatesQueryKey, exact: true })
    form.reset(valuesOf(saved))
  }

  const onSave = form.handleSubmit(async (values) => {
    setNotice(undefined)
    setStale(false)
    try {
      store(await saveEmailTemplate(template.key, draftOf(values), template.version))
      setNotice('Template saved.')
    } catch (error) {
      if (error instanceof ApiFieldError && error.status === 409) setStale(true)
      else showServerErrors(form, error, [...fields])
    }
  })

  const onPreview = form.handleSubmit(async (values) => {
    setNotice(undefined)
    try {
      setPreview(await previewEmailTemplate(template.key, draftOf(values)))
    } catch (error) {
      showServerErrors(form, error, [...fields])
    }
  })

  const test = useMutation({
    mutationFn: () => sendTestEmail(template.key, draftOf(form.getValues())),
    onSuccess: (sent) => {
      setDialog(undefined)
      setNotice(`Test email sent to ${sent.sentTo}.`)
    },
    onError: (error) => {
      // A 400 means the draft itself is wrong: show it on the fields, not in the dialog.
      if (error instanceof ApiFieldError && error.status === 400) {
        setDialog(undefined)
        showServerErrors(form, error, [...fields])
      }
    },
  })
  const reset = useMutation({
    mutationFn: () => resetEmailTemplate(template.key),
    onSuccess: (restored) => {
      setDialog(undefined)
      setStale(false)
      setPreview(undefined)
      store(restored)
      setNotice('Template reset to the predefined wording.')
    },
  })

  const closeDialog = () => {
    setDialog(undefined)
    test.reset()
    reset.reset()
  }
  const reloadLatest = async () => {
    const fresh = await reload()
    if (!fresh) return
    form.reset(valuesOf(fresh))
    setStale(false)
    setNotice(undefined)
  }
  const testError = test.error instanceof ApiFieldError && test.error.status === 400 ? undefined : test.error ? errorMessage(test.error) : undefined

  return (
    <form onSubmit={(event) => (canManage ? void onSave(event) : event.preventDefault())} noValidate className="flex flex-wrap items-start gap-5">
      <div className="min-w-0 flex-[1_1_480px]">
        <Card>
          <CardHeader title="Content" />
          <CardContent className="flex flex-col gap-4">
            {hasSubject && (
              <div className="flex flex-col gap-1.5">
                <Label htmlFor="template-subject">Subject</Label>
                <Input id="template-subject" readOnly={!canManage} maxLength={200} aria-invalid={!!errors.subject} {...form.register('subject', dropPreview)} />
                {errors.subject && (
                  <p role="alert" className="text-xs text-danger">
                    {errors.subject.message}
                  </p>
                )}
              </div>
            )}
            <div className="flex flex-col gap-1.5">
              <Label htmlFor="template-body">Body</Label>
              <Textarea id="template-body" readOnly={!canManage} rows={10} maxLength={10000} aria-invalid={!!errors.body} {...form.register('body', dropPreview)} />
              {errors.body && (
                <p role="alert" className="text-xs text-danger">
                  {errors.body.message}
                </p>
              )}
            </div>
            {canManage && <PlaceholderChips template={template} />}
            {errors.root && (
              <p role="alert" className="text-sm text-danger">
                {errors.root.message}
              </p>
            )}
            {stale && (
              <div role="alert" className="flex flex-wrap items-center gap-3 text-sm text-danger">
                {staleMessage}
                <Button type="button" variant="secondary" size="sm" onClick={() => requestDiscard(() => void reloadLatest())}>
                  Reload
                </Button>
              </div>
            )}
            {notice && (
              <p role="status" className="text-sm text-success">
                {notice}
              </p>
            )}
            {canManage && (
              <div className="flex flex-wrap gap-2 border-t border-divider pt-4">
                <Button type="submit" disabled={isSubmitting}>
                  Save
                </Button>
                <Button type="button" variant="secondary" onClick={() => void onPreview()}>
                  Preview
                </Button>
                <Button type="button" variant="secondary" onClick={() => setDialog('test')}>
                  Send me a test email
                </Button>
                <Button type="button" variant="ghost" className="ml-auto" onClick={() => setDialog('reset')}>
                  Reset to predefined
                </Button>
              </div>
            )}
          </CardContent>
        </Card>
      </div>
      <div className="min-w-0 flex-[1_1_360px]">
        <TemplatePreview preview={preview} />
      </div>
      {dialog === 'test' && (
        <ConfirmDialog
          title="Send a test email"
          description="Sends the draft as shown, with “[Test]” in front of the subject, to your own email address. Nothing is saved."
          confirmLabel="Send test email"
          pending={test.isPending}
          error={testError}
          onConfirm={() => test.mutate()}
          onClose={closeDialog}
        />
      )}
      {dialog === 'reset' && (
        <ConfirmDialog
          title="Reset to the predefined wording"
          description="Replaces the saved subject and body with the predefined wording. Your edits are lost."
          confirmLabel="Reset"
          pending={reset.isPending}
          error={reset.error ? errorMessage(reset.error) : undefined}
          onConfirm={() => reset.mutate()}
          onClose={closeDialog}
        />
      )}
    </form>
  )
}
