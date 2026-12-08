const maxBytes = 10 * 1024 * 1024

/** Client-side mirror of the upload rules: a PDF or a Word (.docx) file of at most 10 MB; the server checks the content. */
export function validateHsFile(file: File | undefined): string | undefined {
  if (!file) return 'Choose a PDF or Word (.docx) file.'
  const name = file.name.toLowerCase()
  if (!name.endsWith('.pdf') && !name.endsWith('.docx')) return 'Only PDF and Word (.docx) files are accepted.'
  if (file.size > maxBytes) return 'The file must be 10 MB or smaller.'
  return undefined
}
