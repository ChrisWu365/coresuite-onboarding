/** The largest page the API accepts. */
const MAX_PAGE = 1_000_000

/** A list's `page` in the URL: a whole number from 2 to the API's largest. Page 1 and anything else leave the URL. */
export function pageParam(value: unknown): number | undefined {
  const page = Number(value)
  return Number.isInteger(page) && page > 1 && page <= MAX_PAGE ? page : undefined
}
