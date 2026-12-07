const minimum = 10_000_000
const maximum = 150_000_000
const primaryWeights = [3, 2, 7, 6, 5, 4, 3, 2]
const secondaryWeights = [7, 4, 3, 2, 5, 2, 7, 6]

export const invalidIrdMessage = 'This is not a valid IRD number.'

// Remainder 0 gives check digit 0, otherwise 11 - remainder (which can be 10: no digit fits).
function checkDigit(padded: string, weights: number[]): number {
  const sum = weights.reduce((total, weight, index) => total + Number(padded[index]) * weight, 0)
  const remainder = sum % 11
  return remainder === 0 ? 0 : 11 - remainder
}

/**
 * The 9-digit form of a valid IRD number, or undefined. Mirrors `NzIrdNumber.cs` in the Hr module
 * (`backend/src/Modules/CoreSuite.Modules.Hr/Candidates/NzIrdNumber.cs`); the server stays the authority.
 */
export function normalizeIrd(input: string): string | undefined {
  const digits = input.replaceAll(' ', '').replaceAll('-', '')
  if (!/^\d{8,9}$/.test(digits)) return undefined
  const padded = digits.padStart(9, '0')
  const number = Number(padded)
  if (number < minimum || number > maximum) return undefined
  let expected = checkDigit(padded, primaryWeights)
  if (expected === 10) expected = checkDigit(padded, secondaryWeights)
  return expected === Number(padded[8]) ? padded : undefined
}
