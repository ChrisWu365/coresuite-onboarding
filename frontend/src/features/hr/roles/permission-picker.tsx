import { permissionLabels } from './permission-labels'
import { effective, missingNeeds } from './permission-rules'
import type { PermissionInfo, PermissionKey } from './roles-api'

type Props = Readonly<{
  infos: readonly PermissionInfo[]
  /** What was ticked by hand; included permissions are worked out from it. */
  chosen: readonly PermissionKey[]
  /** Absent: the role is only looked at, so only what it holds is listed. */
  onChange?: (chosen: PermissionKey[]) => void
}>

export const permissionInputId = (key: PermissionKey) => `permission-${key}`

/** The permissions by area (AC-35.4, AC-35.5, AC-35.16, AC-35.17): one fieldset per area, one checkbox per permission. */
export function PermissionPicker({ infos, chosen, onChange }: Props) {
  const { full, includedBy } = effective(chosen, infos)
  const byKey = new Map(infos.map((info) => [info.key, info]))
  const shown = (Object.keys(permissionLabels) as PermissionKey[])
    .map((key) => byKey.get(key))
    .filter((info): info is PermissionInfo => !!info && (!!onChange || full.has(info.key)))
  const groups = [...new Set(shown.map((info) => permissionLabels[info.key].group))]

  return (
    <div>
      {groups.map((group) => (
        <fieldset key={group} className="border-t border-border py-3">
          <legend className="float-left mb-1 w-full text-[13px] font-semibold text-foreground">{group}</legend>
          <div className="clear-both">
            {shown
              .filter((info) => permissionLabels[info.key].group === group)
              .map((info) => {
                const { key, grantable } = info
                const { label, text, needsReason } = permissionLabels[key]
                const by = onChange ? includedBy.get(key) : undefined
                const why = by ? `Included by ${permissionLabels[by].label}` : onChange && !grantable ? 'You do not hold this permission' : undefined
                const need = onChange ? missingNeeds(info, full) : []
                const id = permissionInputId(key)
                const described = [text && `${id}-text`, why && `${id}-why`, need.length > 0 && `${id}-need`].filter(Boolean).join(' ')
                return (
                  <div key={key} className="py-1.5">
                    <div className="flex items-start gap-2.5">
                      <input
                        id={id}
                        type="checkbox"
                        className="mt-0.5 size-4 flex-none accent-accent"
                        checked={full.has(key)}
                        disabled={!onChange || !!by || !grantable}
                        aria-describedby={described || undefined}
                        onChange={(event) => onChange?.(event.target.checked ? [...chosen, key] : chosen.filter((other) => other !== key))}
                      />
                      <div className="flex flex-col">
                        <label htmlFor={id} className="font-medium text-foreground">
                          {label}
                        </label>
                        {text && <span id={`${id}-text`} className="text-xs text-muted-foreground">{text}</span>}
                        {why && <span id={`${id}-why`} className="text-xs text-body">{why}</span>}
                      </div>
                    </div>
                    {need.length > 0 && (
                      <p id={`${id}-need`} role="alert" className="mt-1 ml-6.5 text-xs font-medium text-danger">
                        Also tick: {need.map((other) => permissionLabels[other].label).join(', ')}. {needsReason}
                      </p>
                    )}
                  </div>
                )
              })}
          </div>
        </fieldset>
      ))}
    </div>
  )
}
