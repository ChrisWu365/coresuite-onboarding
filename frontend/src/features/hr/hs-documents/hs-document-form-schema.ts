import { z } from 'zod'
import { validateHsFile } from './hs-source-file'

const fileSchema = z.custom<FileList>().superRefine((files, context) => {
  const problem = validateHsFile(files?.[0])
  if (problem) context.addIssue({ code: 'custom', message: problem })
})

export const uploadSchema = z.object({
  title: z.string().trim().min(1, 'Title is required.').max(200, 'Title must be 200 characters or fewer.'),
  description: z.string().trim().max(2000, 'Description must be 2000 characters or fewer.'),
  isMandatory: z.boolean(),
  file: fileSchema,
})
// A new version has no document fields: any value passes, the file is validated alone.
export const publishSchema = uploadSchema.extend({ title: z.string(), description: z.string() })
export type HsDocumentValues = z.infer<typeof uploadSchema>
