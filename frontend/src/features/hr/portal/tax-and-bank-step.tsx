import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import { NativeSelect } from '@/components/ui/native-select'
import { kiwiSaverOptions } from '@/features/hr/shared/onboarding-labels'
import { saveTaxAndBank } from './portal-api'
import { taxAndBankFields, taxAndBankSchema, type TaxAndBankValues } from './step-schemas'
import { Field, TextField } from '@/features/hr/shared/text-field'
import { runSave, StepShell, type StepProps } from './step-shell'
import { kiwiSaverRates, taxCodes } from './tax-codes'

/** Step 3 (AC-10.11 to AC-10.14): IRD number, tax code, KiwiSaver and the bank account. */
export function TaxAndBankStep({ token, form: saved, onSaved, onBack, onBlocked }: StepProps) {
  const o = saved.onboarding
  const form = useForm<TaxAndBankValues>({
    resolver: zodResolver(taxAndBankSchema),
    defaultValues: {
      irdNumber: o.irdNumber ?? '',
      taxCode: (o.taxCode ?? '') as TaxAndBankValues['taxCode'],
      kiwiSaverStatus: o.kiwiSaverStatus ?? ('' as TaxAndBankValues['kiwiSaverStatus']),
      kiwiSaverRate: o.kiwiSaverRate == null ? '' : String(Number(o.kiwiSaverRate)),
      bankAccount: o.bankAccount ?? '',
    },
  })
  const { errors, isSubmitting } = form.formState
  const enrolled = useWatch({ control: form.control, name: 'kiwiSaverStatus' }) === 'Enrolled'

  const onSubmit = form.handleSubmit((values) =>
    runSave(form, [...taxAndBankFields], onBlocked, async () => {
      const saved = await saveTaxAndBank(token, {
        irdNumber: values.irdNumber,
        taxCode: values.taxCode,
        kiwiSaverStatus: values.kiwiSaverStatus,
        kiwiSaverRate: values.kiwiSaverStatus === 'Enrolled' ? Number(values.kiwiSaverRate) : null,
        bankAccount: values.bankAccount,
      })
      await onSaved(saved.completedSteps)
    }),
  )

  return (
    <StepShell title="Tax and bank" onSubmit={() => void onSubmit()} onBack={onBack} pending={isSubmitting} rootError={errors.root?.message}>
      <TextField
        id="portal-irdNumber"
        label="IRD number"
        inputMode="numeric"
        hint="8 or 9 digits, for example 49-091-850."
        error={errors.irdNumber?.message}
        registration={form.register('irdNumber')}
      />
      <Field id="portal-taxCode" label="Tax code" error={errors.taxCode?.message} hint="The code from your IR330 form.">
        <NativeSelect id="portal-taxCode" aria-invalid={!!errors.taxCode} {...form.register('taxCode')}>
          <option value="">Choose…</option>
          {taxCodes.map((code) => (
            <option key={code} value={code}>
              {code}
            </option>
          ))}
        </NativeSelect>
      </Field>
      <Field id="portal-kiwiSaverStatus" label="KiwiSaver" error={errors.kiwiSaverStatus?.message}>
        <NativeSelect id="portal-kiwiSaverStatus" aria-invalid={!!errors.kiwiSaverStatus} {...form.register('kiwiSaverStatus')}>
          <option value="">Choose…</option>
          {kiwiSaverOptions.map((option) => (
            <option key={option.value} value={option.value}>
              {option.label}
            </option>
          ))}
        </NativeSelect>
      </Field>
      {enrolled && (
        <Field id="portal-kiwiSaverRate" label="KiwiSaver contribution rate" error={errors.kiwiSaverRate?.message}>
          <NativeSelect id="portal-kiwiSaverRate" aria-invalid={!!errors.kiwiSaverRate} {...form.register('kiwiSaverRate')}>
            <option value="">Choose…</option>
            {kiwiSaverRates.map((rate) => (
              <option key={rate} value={rate}>
                {rate} %
              </option>
            ))}
          </NativeSelect>
        </Field>
      )}
      <TextField
        id="portal-bankAccount"
        label="Bank account number"
        inputMode="numeric"
        hint="For example 12-3456-7890123-00."
        error={errors.bankAccount?.message}
        registration={form.register('bankAccount')}
      />
    </StepShell>
  )
}
