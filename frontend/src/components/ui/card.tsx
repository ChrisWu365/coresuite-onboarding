import * as React from "react"
import { cn } from "cn"

/** A content section: white surface, 1 px border, 10 px radius, no shadow. */
function Card({ className, ...props }: React.ComponentProps<"section">) {
  return <section data-slot="card" className={cn("overflow-hidden rounded-card border border-border bg-surface", className)} {...props} />
}

type CardHeaderProps = Omit<React.ComponentProps<"div">, "title"> & {
  title: React.ReactNode
  /** Right-aligned actions (buttons, links). */
  actions?: React.ReactNode
}

/** The 52 px header: the section title (an `h2`) and its actions on the right. */
function CardHeader({ title, actions, className, ...props }: CardHeaderProps) {
  return (
    <div
      data-slot="card-header"
      className={cn("flex min-h-[52px] flex-wrap items-center gap-x-3 gap-y-2 border-b border-border px-5 py-2.5", className)}
      {...props}
    >
      <h2 className="text-heading text-foreground">{title}</h2>
      {actions && <div className="ml-auto flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  )
}

function CardContent({ className, ...props }: React.ComponentProps<"div">) {
  return <div data-slot="card-content" className={cn("px-5 py-4", className)} {...props} />
}

export { Card, CardHeader, CardContent }
