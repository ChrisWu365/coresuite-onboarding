import { Button } from '@/components/ui/button'

// "page" replaces a whole page body or table; "inline" sits inside a section next to its heading.
const variants = {
  page: { wrapper: 'flex flex-col items-center gap-3', message: 'p-12 pb-0 text-center text-sm text-rose-700' },
  inline: { wrapper: 'flex items-center gap-3', message: 'text-sm text-rose-700' },
} as const

type Props = Readonly<{
  message: string
  /** Omit when retrying cannot help (e.g. the record does not exist). */
  onRetry?: () => void
  variant?: keyof typeof variants
}>

/** The load-error state of a query: an alert plus a Retry action. */
export function LoadError({ message, onRetry, variant = 'page' }: Props) {
  const classes = variants[variant]
  return (
    <div className={classes.wrapper}>
      <p role="alert" className={classes.message}>
        {message}
      </p>
      {onRetry && (
        <Button variant="outline" size="sm" onClick={onRetry}>
          Retry
        </Button>
      )}
    </div>
  )
}
