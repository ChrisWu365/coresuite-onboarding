import { fireEvent } from '@testing-library/react'

/**
 * A stand-in for a `FileList`, which jsdom cannot build. It must pass `instanceof FileList`: react-hook-form hands such a
 * list on as the same object, where it would copy an array and so hide a watcher that missed a change.
 */
export function fileListOf(...files: File[]): FileList {
  const list = Object.create(FileList.prototype) as FileList
  files.forEach((file, index) => Object.defineProperty(list, index, { configurable: true, enumerable: true, value: file }))
  return Object.defineProperty(list, 'length', { configurable: true, writable: true, value: files.length })
}

/**
 * Chooses files the way a browser holds them: `value = ''` empties the same list object in place. A plain
 * `fireEvent.change` with `files: []` hands over a new list instead.
 */
export function chooseInBrowser(input: HTMLElement, ...files: File[]) {
  const list = fileListOf(...files)
  Object.defineProperty(input, 'value', {
    configurable: true,
    get: () => ((input as HTMLInputElement).files?.length ? 'C:\\fakepath\\file' : ''),
    set: () => {
      files.forEach((_, index) => Reflect.deleteProperty(list, index))
      Object.assign(list, { length: 0 })
    },
  })
  fireEvent.change(input, { target: { files: list } })
}
