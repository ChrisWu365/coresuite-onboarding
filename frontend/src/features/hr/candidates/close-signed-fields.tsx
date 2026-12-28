import type { UseFormReturn } from 'react-hook-form'
import { Input } from '@/components/ui/input'
import { NativeSelect } from '@/components/ui/native-select'
import { Textarea } from '@/components/ui/textarea'
import { nzToday } from '@/features/hr/shared/nz-today'
import { Field } from '@/features/hr/shared/text-field'
import type { CloseSignedValues } from './close-signed-schema'
import { conditionLabels, noticeLabels } from './closing-labels'

const noteHint = 'Everyone who can open this candidate sees it. Do not write health, identity or bank details.'

/** The ids of the hint and the error that describe one control. */
const describedBy = (id: string, error: string | undefined, hint = false) =>
  [hint && `${id}-hint`, error && `${id}-error`].filter(Boolean).join(' ') || undefined

type Props = Readonly<{ form: UseFormReturn<CloseSignedValues>; signedDay: string | null }>

function WithdrewFields({ form, signedDay }: Props) {
  const { toldOn, toldBy } = form.formState.errors
  return (
    <>
      <Field id="close-told-on" label="Date they told you" error={toldOn?.message}>
        <Input
          id="close-told-on"
          type="date"
          min={signedDay ?? undefined}
          max={nzToday()}
          aria-invalid={!!toldOn}
          aria-describedby={describedBy('close-told-on', toldOn?.message)}
          {...form.register('toldOn')}
        />
      </Field>
      <Field id="close-told-by" label="How they told you" error={toldBy?.message}>
        <NativeSelect id="close-told-by" aria-invalid={!!toldBy} aria-describedby={describedBy('close-told-by', toldBy?.message)} {...form.register('toldBy')}>
          <option value="">Choose</option>
          {Object.entries(noticeLabels).map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
        </NativeSelect>
      </Field>
    </>
  )
}

function ConditionField({ form, inductionSigned }: Readonly<{ form: Props['form']; inductionSigned: boolean }>) {
  const error = form.formState.errors.condition?.message
  return (
    <Field id="close-condition" label="Condition" hint="Choose only a condition that the signed agreement states." error={error}>
      <NativeSelect id="close-condition" aria-invalid={!!error} aria-describedby={describedBy('close-condition', error, true)} {...form.register('condition')}>
        <option value="">Choose</option>
        {Object.entries(conditionLabels)
          .filter(([value]) => value !== 'HsInduction' || !inductionSigned)
          .map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
      </NativeSelect>
    </Field>
  )
}

function NoteField({ form, label }: Readonly<{ form: Props['form']; label: string }>) {
  const error = form.formState.errors.note?.message
  return (
    <Field id="close-note" label={label} hint={noteHint} error={error}>
      <Textarea id="close-note" rows={3} aria-invalid={!!error} aria-describedby={describedBy('close-note', error, true)} {...form.register('note')} />
    </Field>
  )
}

type OutcomeFieldsProps = Props & Readonly<{ outcome: CloseSignedValues['outcome']; condition: CloseSignedValues['condition']; inductionSigned: boolean }>

/** AC-46.8 to 46.10: the fields of the chosen outcome, and nothing before one is chosen. */
export function OutcomeFields({ form, signedDay, outcome, condition, inductionSigned }: OutcomeFieldsProps) {
  if (outcome === 'Withdrew') {
    return (
      <>
        <WithdrewFields form={form} signedDay={signedDay} />
        <NoteField form={form} label="Note (optional)" />
      </>
    )
  }
  if (outcome === 'ConditionNotMet') {
    return (
      <>
        <ConditionField form={form} inductionSigned={inductionSigned} />
        <NoteField form={form} label={condition === 'Other' ? 'Which condition' : 'Note (optional)'} />
      </>
    )
  }
  return outcome === 'EnteredInError' ? <NoteField form={form} label="What was wrong" /> : null
}
