import { createFileRoute } from '@tanstack/react-router'
import { ImportPage } from '@/features/hr/employee-import/import-page'

// AC-54.1: the import writes employees and sites and reads personal details, so it needs all four.
export const Route = createFileRoute('/app/employees/import')({
  staticData: { access: ['employees.manage', 'sites.manage', 'sensitive_data.read', 'pay.read'] },
  component: ImportPage,
})
