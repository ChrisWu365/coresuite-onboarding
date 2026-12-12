import * as React from "react"
import { cn } from "cn"

/** A native `<select>` in the shared control style (use it for short option lists). */
function NativeSelect({ className, ...props }: React.ComponentProps<"select">) {
  return (
    <select
      data-slot="native-select"
      className={cn(
        "h-10 w-full min-w-0 rounded-control border border-border-strong bg-surface px-2.5 text-sm text-foreground transition-colors focus-visible:border-accent focus-visible:outline-offset-0 disabled:cursor-not-allowed disabled:bg-subtle disabled:opacity-60 aria-invalid:border-danger",
        className
      )}
      {...props}
    />
  )
}

export { NativeSelect }
