import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { usePortalCompany } from './portal-company'
import { PortalFrame } from './portal-frame'

describe('PortalFrame', () => {
  it('AC-25.1 shows a 56 px header with the mark, CoreSuite and Secure link above a single 640 px column', () => {
    render(
      <PortalFrame>
        <p>Page body</p>
      </PortalFrame>,
    )

    const header = screen.getByRole('banner')
    expect(header.className).toContain('h-14')
    expect(within(header).getByText('CoreSuite')).toBeTruthy()
    expect(within(header).getByText('Secure link')).toBeTruthy()
    const main = screen.getByRole('main')
    expect(main.className).toContain('max-w-160')
    expect(main.className).toContain('p-4')
    expect(within(main).getByText('Page body')).toBeTruthy()
  })

  it('AC-25.1 has no navigation and no sign-in', () => {
    render(
      <PortalFrame>
        <p>Page body</p>
      </PortalFrame>,
    )

    expect(screen.queryByRole('navigation')).toBeNull()
    expect(screen.queryByRole('link')).toBeNull()
    expect(screen.queryByRole('button')).toBeNull()
  })
})

describe('PortalFrame company name', () => {
  function Reporter({ name }: Readonly<{ name: string | null | undefined }>) {
    usePortalCompany(name)
    return <p>Page body</p>
  }

  it('AC-34.21 shows the company a page reports in the header, and drops it when the page goes', () => {
    const { rerender } = render(
      <PortalFrame>
        <Reporter name="Harbour Crew" />
      </PortalFrame>,
    )
    expect(within(screen.getByRole('banner')).getByText('Harbour Crew')).toBeTruthy()

    rerender(
      <PortalFrame>
        <Reporter name={null} />
      </PortalFrame>,
    )
    expect(screen.queryByText('Harbour Crew')).toBeNull()
  })
})
