const maxBytes = 10 * 1024 * 1024
const extensions = ['.pdf', '.jpg', '.jpeg', '.png']

/** Mirrors the server rules for the right-to-work proof (PDF, JPEG or PNG, at most 10 MB); the server re-checks the content. */
export function proofFileProblem(file: File | undefined): string | undefined {
  if (!file) return 'Upload a proof of your right to work.'
  if (!extensions.some((extension) => file.name.toLowerCase().endsWith(extension))) return 'Only PDF, JPEG or PNG files are accepted.'
  if (file.size > maxBytes) return 'The file must be 10 MB or smaller.'
  return undefined
}
