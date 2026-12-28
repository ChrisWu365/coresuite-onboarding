/**
 * A paged answer remembers what its numbers were asked for. While the next answer loads the previous one is still shown,
 * and its tab counts and total stay true as long as only something they do not depend on has changed (AC-52.10).
 */
export type Asked = Readonly<{
  /** The parts of the request the tab counts depend on. */
  countsFor: string
  /** The parts the total depends on. */
  totalFor: string
}>

export async function asked<Page>(request: Promise<Page>, parts: Asked): Promise<Page & Asked> {
  return { ...(await request), ...parts }
}
