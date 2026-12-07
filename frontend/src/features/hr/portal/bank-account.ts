export const invalidBankAccountMessage = 'Enter the account as 12-3456-7890123-00.'

/**
 * `BB-BBBB-AAAAAAA-SSS` (suffix padded to 3 digits) for a well-formed NZ account number, or undefined. Mirrors
 * `NzBankAccount.cs` in the Hr module (`backend/src/Modules/CoreSuite.Modules.Hr/Candidates/NzBankAccount.cs`):
 * the shape only, no per-bank check digit.
 */
export function normalizeBankAccount(input: string): string | undefined {
  const text = input.trim()
  let parts: string[]
  if (/[- ]/.test(text)) parts = text.split(/[- ]/)
  else parts = text.length === 15 || text.length === 16 ? [text.slice(0, 2), text.slice(2, 6), text.slice(6, 13), text.slice(13)] : []
  if (parts.length !== 4 || !parts.every((part) => /^\d+$/.test(part))) return undefined
  const [bank, branch, account, suffix] = parts as [string, string, string, string]
  if (bank.length !== 2 || branch.length !== 4 || account.length !== 7 || ![2, 3].includes(suffix.length)) return undefined
  return `${bank}-${branch}-${account}-${suffix.padStart(3, '0')}`
}
