import { Link } from '@tanstack/react-router'
import { Layers } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { usePlatformAdmin } from './use-platform-admin'

/** AC-45.12: the way to the console on the card of a page where the company cannot be used; nothing without the platform right. */
export function PlatformAdminButton() {
  if (!usePlatformAdmin()) return null
  return (
    <Button variant="secondary" asChild>
      <Link to="/platform">
        <Layers />
        Open Platform Admin
      </Link>
    </Button>
  )
}
