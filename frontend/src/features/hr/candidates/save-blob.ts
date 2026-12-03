const revokeDelayMs = 1000

/** Hands a downloaded blob to the browser as a file with the given name. */
export function saveBlob(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = fileName
  document.body.append(anchor)
  anchor.click()
  anchor.remove()
  // Revoking straight after click() can cancel the download in Safari and older engines.
  setTimeout(() => URL.revokeObjectURL(url), revokeDelayMs)
}
