import { fireEvent, render, screen } from '@testing-library/react'
import { useForm } from 'react-hook-form'
import { expect, it, vi } from 'vitest'
import { FileInput, formatFileSize } from './file-input'

const pdf = new File(['x'.repeat(2048)], 'agreement.pdf', { type: 'application/pdf' })

function Form({ error, onSubmit }: Readonly<{ error?: string; onSubmit?: (files: FileList | undefined) => void }>) {
  const { register, handleSubmit } = useForm<{ file: FileList }>()
  return (
    <form onSubmit={(event) => void handleSubmit((values) => onSubmit?.(values.file))(event)}>
      <FileInput label="Contract file" hint="PDF, up to 10 MB" accept=".pdf" error={error} {...register('file')} />
      <button type="submit">Save</button>
    </form>
  )
}

it('AC-21.13 shows the drop zone with its hint, and the file input is named by the label', () => {
  render(<Form />)

  expect(screen.getByText('PDF, up to 10 MB')).toBeTruthy()
  const input = screen.getByLabelText<HTMLInputElement>('Contract file')
  expect(input.type).toBe('file')
  expect(input.accept).toBe('.pdf')
  expect(input.closest('label')).toBeTruthy()
})

it('AC-21.13 shows the chosen file name and size, and hands the file to react-hook-form', async () => {
  const onSubmit = vi.fn()
  render(<Form onSubmit={onSubmit} />)

  fireEvent.change(screen.getByLabelText('Contract file'), { target: { files: [pdf] } })

  expect(screen.getByText('agreement.pdf')).toBeTruthy()
  expect(screen.getByText('2 KB')).toBeTruthy()
  fireEvent.click(screen.getByRole('button', { name: 'Save' }))
  await vi.waitFor(() => expect(onSubmit).toHaveBeenCalled())
})

it('AC-21.13 Remove clears the chosen file and shows the drop zone again', () => {
  render(<Form />)
  const input = screen.getByLabelText('Contract file')
  fireEvent.change(input, { target: { files: [pdf] } })

  fireEvent.click(screen.getByRole('button', { name: 'Remove' }))

  expect(screen.queryByText('agreement.pdf')).toBeNull()
  expect(screen.getByText('Choose a file')).toBeTruthy()
})

it('AC-21.13 takes a dropped file the same way as a chosen one', () => {
  render(<Form />)
  const input = screen.getByLabelText('Contract file')
  // jsdom cannot build a FileList; give the input a writable `files` like a browser's.
  let current: File[] = []
  Object.defineProperty(input, 'files', { configurable: true, get: () => current, set: (value: File[]) => (current = value) })

  fireEvent.drop(input.closest('label')!, { dataTransfer: { files: [pdf] } })

  expect(screen.getByText('agreement.pdf')).toBeTruthy()
})

it('AC-21.13 shows the error under the field and ties it to the input', () => {
  render(<Form error="Choose a PDF file." />)

  expect(screen.getByRole('alert').textContent).toBe('Choose a PDF file.')
  const input = screen.getByLabelText('Contract file')
  expect(input.getAttribute('aria-invalid')).toBe('true')
  // The hint also describes the input, next to the error.
  expect(input.getAttribute('aria-describedby')?.split(' ')).toContain(screen.getByRole('alert').id)
})

it('AC-21.13 formats sizes in B, KB and MB', () => {
  expect(formatFileSize(12)).toBe('12 B')
  expect(formatFileSize(2048)).toBe('2 KB')
  expect(formatFileSize(3 * 1024 * 1024)).toBe('3.0 MB')
})

it('AC-21.13 ties the hint and the error to the input and keeps the caller\'s description', () => {
  render(
    <>
      <p id="extra">Extra help</p>
      <FileInput label="Template file" hint="PDF, up to 10 MB" error="Choose a PDF" aria-describedby="extra" />
    </>,
  )

  const input = screen.getByLabelText('Template file')
  const described = (input.getAttribute('aria-describedby') ?? '').split(' ')
  expect(described).toHaveLength(3)
  expect(described[0]).toBe('extra')
  expect(document.getElementById(described[1] ?? '')?.textContent).toBe('PDF, up to 10 MB')
  expect(document.getElementById(described[2] ?? '')?.textContent).toBe('Choose a PDF')
})

it('AC-21.13 leaves aria-describedby off when there is no hint, error or caller description', () => {
  render(<FileInput label="Template file" />)

  expect(screen.getByLabelText('Template file').hasAttribute('aria-describedby')).toBe(false)
})
