import * as React from "react"
import { cva } from "class-variance-authority"
import { CircleAlert, Info, TriangleAlert } from "lucide-react"
import { cn } from "cn"

const alertVariants = cva("flex flex-wrap items-center gap-3 rounded-card border px-4 py-3", {
  variants: {
    tone: {
      info: "border-info-border bg-info-soft",
      warning: "border-warning-border bg-warning-soft",
      danger: "border-danger-border bg-danger-soft",
    },
  },
})
const iconTone = { info: "text-info", warning: "text-warning", danger: "text-danger" } as const
const icons = { info: Info, warning: TriangleAlert, danger: CircleAlert } as const

type AlertProps = Omit<React.ComponentProps<"div">, "title"> & {
  tone: keyof typeof icons
  title: React.ReactNode
  /** An optional action (a button or link) on the right. */
  action?: React.ReactNode
}

/** Info, warning or danger message with icon, title, text and an optional action. Danger is announced as an alert. */
function Alert({ tone, title, children, action, className, ...props }: AlertProps) {
  const Icon = icons[tone]
  return (
    <div data-slot="alert" role={tone === "danger" ? "alert" : "status"} className={cn(alertVariants({ tone }), className)} {...props}>
      <Icon aria-hidden="true" className={cn("size-[18px] shrink-0", iconTone[tone])} />
      <div className="min-w-0 flex-1 basis-72">
        <div className="font-semibold text-foreground">{title}</div>
        {children && <div className="text-[13px] text-body">{children}</div>}
      </div>
      {action}
    </div>
  )
}

export { Alert }
