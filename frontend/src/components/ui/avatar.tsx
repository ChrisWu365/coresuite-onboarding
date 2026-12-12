import { cn } from 'cn'

const sizes = { sm: 'size-7 text-[10px]', lg: 'size-[52px] text-[19px]' } as const

/** The first letters of the first and last word of a name ("Aroha Ngata" -> "AN"). */
export function initialsOf(name: string): string {
  const words = name.trim().split(/\s+/).filter(Boolean)
  const letters = words.length > 1 ? [words[0]!, words[words.length - 1]!] : words
  return letters.map((word) => Array.from(word)[0]).join('').toUpperCase()
}

type Props = Readonly<{
  name: string
  /** 28 px in lists, 52 px in a detail header. */
  size?: keyof typeof sizes
}>

/** A person's initials on the soft accent colour. Decorative: the name is always written beside it. */
export function Avatar({ name, size = 'sm' }: Props) {
  return (
    <span
      aria-hidden="true"
      data-slot="avatar"
      className={cn('inline-flex flex-none items-center justify-center rounded-full bg-accent-soft font-semibold text-accent', sizes[size])}
    >
      {initialsOf(name)}
    </span>
  )
}
