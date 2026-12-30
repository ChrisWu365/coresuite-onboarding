// For the text checks of the Compose files and workflows.
import assert from 'node:assert/strict';

/** The text of one top-level block (services entry or `networks:`), up to the next sibling. */
export function block(text, indent, name) {
  const lines = text.split(/\r?\n/);
  const pad = ' '.repeat(indent);
  const start = lines.findIndex((line) => line === `${pad}${name}:`);
  assert.notEqual(start, -1, `${name} not found`);
  const end = lines.findIndex(
    (line, i) => i > start && line.trim() !== '' && !line.trim().startsWith('#') && line.search(/\S/) <= indent,
  );
  return lines.slice(start, end === -1 ? undefined : end).join('\n');
}
