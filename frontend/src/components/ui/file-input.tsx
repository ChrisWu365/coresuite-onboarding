import { FileText, Upload } from 'lucide-react'
import { useEffect, useId, useRef, useState, type ChangeEvent, type ComponentProps, type DragEvent } from 'react'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'

type Props = Omit<ComponentProps<'input'>, 'type' | 'children'> & {
  label: string
  /** The accepted types and size limit, shown in the drop zone. */
  hint?: string
  error?: string
}

export function formatFileSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`
  if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KB`
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}

/**
 * The one file field: a `<label>` drop zone around a visually hidden file input, so the whole zone opens the picker and
 * accepts a dropped file. It is uncontrolled and takes the props of react-hook-form's `register` (`onChange`, `ref`, ...).
 */
export function FileInput({ label, hint, error, className, ref, onChange, 'aria-describedby': describedBy, ...inputProps }: Props) {
  const inputRef = useRef<HTMLInputElement | null>(null)
  const errorId = useId()
  const hintId = useId()
  const [file, setFile] = useState<File>()
  const [dragging, setDragging] = useState(false)

  // A form reset empties the input without a change event.
  useEffect(() => {
    const form = inputRef.current?.form
    const clear = () => setFile(undefined)
    form?.addEventListener('reset', clear)
    return () => form?.removeEventListener('reset', clear)
  }, [])

  const setRefs = (element: HTMLInputElement | null) => {
    inputRef.current = element
    if (typeof ref === 'function') ref(element)
    else if (ref) ref.current = element
  }

  const handleChange = (event: ChangeEvent<HTMLInputElement>) => {
    setFile(event.target.files?.[0])
    onChange?.(event)
  }

  // Putting a new file list on the input and firing its change event keeps one path for picker, drop and Remove.
  const put = (files: FileList | null) => {
    const input = inputRef.current
    if (!input || input.disabled) return
    input.files = files
    input.dispatchEvent(new Event('change', { bubbles: true }))
  }

  const drop = (event: DragEvent<HTMLLabelElement>) => {
    event.preventDefault()
    setDragging(false)
    if (event.dataTransfer.files.length > 0) put(event.dataTransfer.files)
  }

  // Not `value = ''`: a browser empties the same FileList in place, so react-hook-form's watchers see the value they
  // already hold and the form can stay rendered as if the file were still chosen. A new empty list is a new value.
  const remove = () => {
    put(new DataTransfer().files)
    setFile(undefined)
  }

  // The caller's description, the hint and the error all describe the input.
  const describedByIds = [describedBy, hint ? hintId : undefined, error ? errorId : undefined].filter(Boolean).join(' ')

  return (
    <div className={cn('flex flex-col gap-1.5', className)}>
      <span aria-hidden="true" className="text-[13px] font-medium text-foreground">
        {label}
      </span>
      {file && (
        <div className={cn('flex items-center gap-3 rounded-control border bg-surface px-3 py-2.5', error ? 'border-danger' : 'border-border-strong')}>
          <span className="flex size-9 flex-none items-center justify-center rounded-lg bg-accent-soft text-accent">
            <FileText aria-hidden="true" className="size-[18px]" />
          </span>
          <div className="min-w-0 flex-1">
            <p className="truncate font-medium text-foreground">{file.name}</p>
            <p className="text-xs text-muted-foreground">{formatFileSize(file.size)}</p>
          </div>
          <Button type="button" variant="ghost" size="sm" onClick={() => inputRef.current?.click()}>
            Replace
          </Button>
          <Button type="button" variant="ghost" size="sm" onClick={remove}>
            Remove
          </Button>
        </div>
      )}
      <label
        data-dragging={dragging}
        onDragOver={(event) => {
          event.preventDefault()
          setDragging(true)
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={drop}
        className={cn(
          'relative flex cursor-pointer flex-col items-center gap-1 rounded-control border border-dashed px-4 py-5 text-center has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring',
          error ? 'border-danger bg-danger-soft' : dragging ? 'border-accent bg-accent-soft' : 'border-border-strong bg-subtle',
          file && 'hidden',
        )}
      >
        <Upload aria-hidden="true" className="size-5 text-muted-foreground" />
        <span className="text-sm text-foreground">
          <span className="font-semibold text-accent">Choose a file</span> or drag it here
        </span>
        {hint && (
          <span id={hintId} className="text-xs text-muted-foreground">
            {hint}
          </span>
        )}
        <input
          {...inputProps}
          ref={setRefs}
          type="file"
          aria-label={label}
          aria-invalid={error ? true : undefined}
          aria-describedby={describedByIds || undefined}
          onChange={handleChange}
          className="absolute size-px overflow-hidden opacity-0 outline-none"
        />
      </label>
      {error && (
        <p id={errorId} role="alert" className="text-xs font-medium text-danger">
          {error}
        </p>
      )}
    </div>
  )
}
