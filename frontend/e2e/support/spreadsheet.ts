import { crc32, inflateRawSync } from 'node:zlib'

// An .xlsx is a ZIP of XML parts. The import's template is filled in here with node:zlib alone, so no package is needed.

type Entry = Readonly<{ name: string; data: Buffer }>

const END = 0x06054b50
const CENTRAL = 0x02014b50
const LOCAL = 0x04034b50

function readZip(zip: Buffer): Entry[] {
  let end = zip.length - 22
  while (end >= 0 && zip.readUInt32LE(end) !== END) end -= 1
  if (end < 0) throw new Error('Not a ZIP file.')
  const entries: Entry[] = []
  let at = zip.readUInt32LE(end + 16)
  for (let i = 0; i < zip.readUInt16LE(end + 10); i += 1) {
    if (zip.readUInt32LE(at) !== CENTRAL) throw new Error('A damaged ZIP directory.')
    const method = zip.readUInt16LE(at + 10)
    const size = zip.readUInt32LE(at + 20)
    const nameLength = zip.readUInt16LE(at + 28)
    const local = zip.readUInt32LE(at + 42)
    const name = zip.toString('utf8', at + 46, at + 46 + nameLength)
    const start = local + 30 + zip.readUInt16LE(local + 26) + zip.readUInt16LE(local + 28)
    const stored = zip.subarray(start, start + size)
    entries.push({ name, data: method === 0 ? stored : inflateRawSync(stored) })
    at += 46 + nameLength + zip.readUInt16LE(at + 30) + zip.readUInt16LE(at + 32)
  }
  return entries
}

/** Writes the entries uncompressed: a valid ZIP, and the least code. */
function writeZip(entries: readonly Entry[]): Buffer {
  const files: Buffer[] = []
  const directory: Buffer[] = []
  let offset = 0
  for (const { name, data } of entries) {
    const nameBytes = Buffer.from(name, 'utf8')
    const local = Buffer.alloc(30)
    local.writeUInt32LE(LOCAL, 0)
    local.writeUInt16LE(20, 4)
    local.writeUInt32LE(crc32(data), 14)
    local.writeUInt32LE(data.length, 18)
    local.writeUInt32LE(data.length, 22)
    local.writeUInt16LE(nameBytes.length, 26)
    const central = Buffer.alloc(46)
    central.writeUInt32LE(CENTRAL, 0)
    central.writeUInt16LE(20, 4)
    local.copy(central, 6, 4, 30)
    central.writeUInt32LE(offset, 42)
    files.push(local, nameBytes, data)
    directory.push(central, nameBytes)
    offset += 30 + nameBytes.length + data.length
  }
  const size = directory.reduce((sum, part) => sum + part.length, 0)
  const end = Buffer.alloc(22)
  end.writeUInt32LE(END, 0)
  end.writeUInt16LE(entries.length, 8)
  end.writeUInt16LE(entries.length, 10)
  end.writeUInt32LE(size, 12)
  end.writeUInt32LE(offset, 16)
  return Buffer.concat([...files, ...directory, end])
}

const escapeXml = (value: string) => value.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;')

/** The part name of the workbook's first sheet, resolved the way a spreadsheet program does. */
function firstSheet(part: (name: string) => string): string {
  const id = /<(?:\w+:)?sheet\b[^>]*?\br:id="([^"]+)"/.exec(part('xl/workbook.xml'))?.[1]
  const relationships = part('xl/_rels/workbook.xml.rels').match(/<Relationship\b[^>]*>/g) ?? []
  const target = /Target="([^"]+)"/.exec(relationships.find((relationship) => relationship.includes(`Id="${id}"`)) ?? '')?.[1]
  if (!target) throw new Error('The workbook has no first sheet.')
  return target.startsWith('/') ? target.slice(1) : `xl/${target}`
}

/** The template with `rows` written under its headings, each value as text, from column A in the template's order. */
export function fillTemplate(template: Buffer, rows: readonly (readonly string[])[]): Buffer {
  const entries = readZip(template)
  const part = (name: string) => {
    const entry = entries.find((candidate) => candidate.name === name)
    if (!entry) throw new Error(`The workbook has no part ${name}.`)
    return entry.data.toString('utf8')
  }
  const sheetName = firstSheet((name) => part(name))
  const xml = part(sheetName)
  const close = /<\/((?:\w+:)?)sheetData>/.exec(xml)
  if (!close) throw new Error('The first sheet has no heading row.')
  const prefix = close[1]
  const added = rows
    .map((values, index) => {
      const row = index + 2
      const cells = values.map((value, column) => {
        if (value === '') return '' // An empty cell is left out, as a spreadsheet program does.
        const reference = `${String.fromCharCode(65 + column)}${row}`
        return `<${prefix}c r="${reference}" t="inlineStr"><${prefix}is><${prefix}t>${escapeXml(value)}</${prefix}t></${prefix}is></${prefix}c>`
      })
      return `<${prefix}row r="${row}">${cells.join('')}</${prefix}row>`
    })
    .join('')
  const filled = Buffer.from(xml.slice(0, close.index) + added + xml.slice(close.index), 'utf8')
  return writeZip(entries.map((entry) => (entry.name === sheetName ? { name: entry.name, data: filled } : entry)))
}
