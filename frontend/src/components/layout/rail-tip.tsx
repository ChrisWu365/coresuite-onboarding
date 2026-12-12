/**
 * The label of an icon-rail item, shown to the right on hover and keyboard focus. CSS only (no positioning library, so the
 * app shell stays small). The item must carry `group relative` and keeps its own accessible name, so this label is hidden
 * from assistive technology.
 */
export function RailTip({ label }: Readonly<{ label: string }>) {
  return (
    <span
      aria-hidden="true"
      className="pointer-events-none absolute top-1/2 left-full z-50 ml-2 -translate-y-1/2 rounded-control bg-foreground px-2 py-1 text-xs font-medium whitespace-nowrap text-surface opacity-0 shadow-lg group-hover:opacity-100 group-focus-visible:opacity-100"
    >
      {label}
    </span>
  )
}
