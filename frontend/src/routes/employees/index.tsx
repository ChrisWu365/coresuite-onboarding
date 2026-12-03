import { createFileRoute } from '@tanstack/react-router'
import { EmployeesPage } from '@/features/hr/employees/employees-page'

export const Route = createFileRoute('/employees/')({
  component: EmployeesPage,
})
