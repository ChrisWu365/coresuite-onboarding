/** The Active / Inactive pill of an H&S document (list and detail page). */
export function HsActiveBadge({ isActive }: Readonly<{ isActive: boolean }>) {
  const colour = isActive ? 'border-emerald-200 bg-emerald-50 text-emerald-700' : 'border-rose-200 bg-rose-50 text-rose-700'
  return <span className={`rounded-full border px-2.5 py-0.5 text-xs font-medium ${colour}`}>{isActive ? 'Active' : 'Inactive'}</span>
}
