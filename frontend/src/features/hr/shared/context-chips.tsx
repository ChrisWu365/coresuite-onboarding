import { Lock } from 'lucide-react'
import { Chip } from '@/components/ui/chip'

/** Marks a preview: the names and values in it are made up. */
export const SampleDataChip = () => <Chip>Sample data</Chip>

/** Marks a list that nobody can change in the application. */
export const ReadOnlyChip = () => (
  <Chip className="gap-1">
    <Lock aria-hidden="true" className="size-3" />
    Read-only
  </Chip>
)
