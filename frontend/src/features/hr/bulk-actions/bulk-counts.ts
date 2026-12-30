export const some = (count: number) => `${count} ${count === 1 ? 'person' : 'people'}`

/** Who is emailed; what the email is for follows. */
export const gets = (emails: number) => `${some(emails)} ${emails === 1 ? 'gets' : 'get'} one email with a link.`

/** AC-53.19: over 80 a day, the rest may follow on later days. */
export function later(emails: number): string {
  return emails > 80 ? ' If your email account has a daily limit, the rest go out on the following days.' : ''
}
