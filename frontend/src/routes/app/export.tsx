import { createFileRoute } from '@tanstack/react-router'
import { DataExportPage } from '@/features/hr/data-export/data-export-page'

export const Route = createFileRoute('/app/export')({
  staticData: { access: 'company_data.export' },
  component: DataExportPage,
})
