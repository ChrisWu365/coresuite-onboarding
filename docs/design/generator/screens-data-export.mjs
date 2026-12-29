// Slice 51: the Export data page: what the file holds, the confirmation with an authenticator code, the running download and
// the list of exports. One interactive board: the State tweak starts from a situation, the strip decides how the next attempt ends.
import { T, I, btn, badge, input, card, alert, empty, pageHead, page } from './build.mjs'
import { when, click } from './members-parts.mjs'

I.export = '<path d="M12 3v12"></path><path d="m7 10 5 5 5-5"></path><path d="M4 19h16"></path>'
const off = (html) => html.replace('<button', '<button disabled aria-disabled="true"').replace('cursor: pointer', 'cursor: not-allowed; opacity: 0.5')
const small = (t, color = T.muted) => `<span style="font-size: 12px; line-height: 18px; color: ${color}">${t}</span>`
const li = (t) => `<li style="margin: 0 0 4px">${t}</li>`
const list = (items) => `<ul style="margin: 0; padding-left: 18px; color: ${T.text2}">${items.map(li).join('')}</ul>`

const what = card({
  title: 'All data and files of your company',
  body: `<div style="display: flex; flex-direction: column; gap: 16px"><p style="margin: 0; color: ${T.text2}">One ZIP file: employees, candidates, agreements, H&amp;S records, sites, templates, emails, members and the history, as CSV for spreadsheets and as JSON for other systems, and every uploaded or signed file. A README explains it.</p>
${alert('warn', 'The file can be read by anyone who has it', 'It holds bank accounts, IRD numbers, health answers, pay rates and personal documents. Save it only where it is protected, and delete copies you no longer need.')}
<div><div style="font-weight: 600; margin-bottom: 6px">Good to know</div>${list(['Your company must keep its employment records itself. Some must be kept for 6 or 7 years; the README lists what we found. It is not legal advice.', 'CoreSuite keeps no copy of the file. If the download breaks off, start a new one.', 'We email every owner when an export starts.'])}</div>
<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 12px">${when('idle', click('primary', 'Export data', 'open', { ico: 'export' }), true)}${when('running', off(btn('primary', 'Export data', { ico: 'export' })) + small('An export is running.'))}</div></div>`,
})

const th = (t, w) => `<th scope="col" style="width: ${w}%; padding: 8px 12px; font-size: 12px; font-weight: 500; color: ${T.muted}; background: ${T.subtle}; border-bottom: 1px solid ${T.border}; text-align: left">${t}</th>`
const td = (inner) => `<td style="padding: 10px 12px; color: ${T.text2}; border-bottom: 1px solid #F1F0EC; vertical-align: top">${inner}</td>`
const kinds = [['done', 'ok', 'Completed'], ['gaps', 'warn', 'Files missing'], ['run', 'info', 'Running'], ['wait', 'info', 'Starting'], ['stop', 'warn', 'Stopped'], ['fail', 'bad', 'Failed'], ['none', 'neutral', 'Not started']]
const status = kinds.map(([k, tone, label]) => when(`x.${k}`, badge(tone, label), k === 'done')).join('')
const table = `<div style="overflow-x: auto"><table class="t" style="width: 100%; min-width: 720px; font-size: 14px"><thead><tr>${th('Asked for', 20)}${th('By', 26)}${th('Result', 38)}${th('Files', 8)}${th('Size', 8)}</tr></thead><tbody><sc-for list="{{rows}}" as="x" hint-placeholder-count="3"><tr>${td('{{x.at}}')}${td('{{x.by}}')}${td(`<div style="display: flex; flex-direction: column; align-items: flex-start; gap: 4px">${status}${small('{{x.note}}')}</div>`)}${td('{{x.files}}')}${td('{{x.size}}')}</tr></sc-for></tbody></table></div>`
const history = card({
  title: 'Exports', aside: small('Nobody can change or delete this list.'), pad: false,
  body: `${when('loading', `<p role="status" style="margin: 0; padding: 24px 20px; color: ${T.muted}">Loading exports…</p>`)}${when('loadFailed', `<div style="padding: 16px 20px">${alert('bad', 'The exports could not be loaded', 'Check your connection and try again.', click('secondary', 'Try again', 'retry', { size: 'sm' }))}</div>`)}${when('hasRows', table, true)}${when('noRows', empty('No exports yet', 'Exports of your company appear here, with who asked for them.'))}`,
})

const dialog = when('dlg', `<div style="position: fixed; inset: 0; z-index: 20; background: rgba(28, 36, 51, 0.32); display: flex; align-items: center; justify-content: center"><div role="dialog" aria-modal="true" aria-labelledby="ex-title" style="width: 460px; max-width: calc(100% - 32px); box-sizing: border-box; background: ${T.surface}; border-radius: 12px; box-shadow: 0 16px 40px rgba(28, 36, 51, 0.18); padding: 24px; display: flex; flex-direction: column; gap: 16px"><h2 id="ex-title" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">Confirm that it is you</h2>
<p style="margin: 0; color: ${T.text2}">Type the code your authenticator app shows now. If you just used it to sign in, wait for the next one.</p>
${when('eTop', alert('bad', '{{topTitle}}', '{{topText}}'))}
${when('eCode', input('6-digit code', '{{code}}', { error: 'This code is wrong or was used already. Wait for the next one and try again.' }).replace('<input', '<input inputmode="numeric" autocomplete="one-time-code" onInput="{{type}}"'))}${when('okCode', input('6-digit code', '{{code}}').replace('<input', '<input inputmode="numeric" autocomplete="one-time-code" onInput="{{type}}"'), true)}
${when('busy', `<p role="status" style="margin: 0; font-size: 13px; color: ${T.muted}">Checking the code…</p>`)}
<div style="display: flex; justify-content: flex-end; gap: 8px">${when('ready', click('secondary', 'Cancel', 'close') + click('primary', 'Start the download', 'go'), true)}${when('busy', off(btn('secondary', 'Cancel')) + off(btn('primary', 'Start the download')))}</div></div></div>`)

const pick = `<div style="display: flex; flex-wrap: wrap; gap: 4px"><sc-for list="{{nexts}}" as="o" hint-placeholder-count="3"><button type="button" aria-pressed="{{o.on}}" onClick="{{o.pick}}" style="height: 28px; padding: 0 10px; border: 1px solid {{o.line}}; border-radius: ${T.r.pill}; background: {{o.fill}}; color: {{o.ink}}; font: inherit; font-size: 12px; font-weight: 500; cursor: pointer">{{o.label}}</button></sc-for></div>`
const strip = `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; padding: 8px 12px; border: 1px dashed ${T.borderStrong}; border-radius: ${T.r.card}; font-size: 12px; color: ${T.muted}"><span style="font-weight: 600">Prototype only</span><span>Next attempt</span>${pick}${when('running', click('secondary', 'Let the download end', 'end', { size: 'sm' }))}</div>`
const banner = `${when('bRun', alert('info', 'The export is running', 'Your browser shows the progress in its list of downloads. You can go on working; keep the browser open.'))}${when('bDone', alert('ok', 'The whole file was sent', '{{doneText}}'))}${when('bGaps', alert('warn', '2 files could not be included', 'The rest is complete. manifest.json in the ZIP names them and says why.'))}${when('bStop', alert('warn', 'The download was stopped', 'It was cancelled, the connection was lost or too slow, or the person lost access. If your browser saved a file, it is not complete: delete it. Then start a new export.'))}${when('bFail', alert('bad', 'The export failed', 'Something went wrong on the server. If your browser saved a file, it is not complete: delete it. Then start a new export.'))}${when('bNone', alert('warn', 'The download did not start', 'The browser may have blocked it. Start a new export.'))}`
const denied = `<section role="alert" style="display: flex; flex-direction: column; gap: 8px; padding: 48px 0"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">You do not have access to this page</h1></section>`
const main = `${when('allowed', `<div style="display: flex; flex-direction: column; gap: 20px">${strip}${pageHead({ title: 'Export data' })}${banner}${what}${history}</div>`, true)}${when('denied', denied)}${dialog}`

const MAP = {
  'Owner: earlier exports': {}, 'No exports yet': { none: true }, 'Loading': { load: 'loading' }, 'List could not be loaded': { load: 'failed' },
  'Dialog': { dlg: true }, 'Dialog: checking the code': { dlg: true, code: '418203', busy: true }, 'Dialog: wrong or used code': { dlg: true, code: '418203', err: 'code' },
  'Dialog: account locked': { dlg: true, err: 'locked' }, 'Dialog: another export of the company runs': { dlg: true, err: 'running' }, 'Dialog: server busy': { dlg: true, err: 'busy' }, 'Dialog: permission lost meanwhile': { dlg: true, err: 'denied' },
  'Running': { now: 'run' }, 'Completed': { now: 'done' }, 'Completed, files missing': { now: 'gaps' }, 'Stopped': { now: 'stop' }, 'Failed': { now: 'fail' }, 'Not started': { now: 'none' },
  'Admin: no access': { denied: true },
}
const TOP = {
  locked: ['Too many wrong codes', 'Your account is locked for 5 minutes. Try again after that.'], running: ['An export is already running', 'Your company can run one export at a time.'],
  busy: ['The server is busy', 'Try again later.'], denied: ['You do not have permission to do this', 'Ask an owner of your company.'],
}
page({
  file: 'DataExport.dc.html', title: 'Export data', active: 'export', main, h: 1000, role: '{{roleLine}}', navIf: { export: 'allowed' }, extra: { nav: ['Settings', ['export', 'Export data', 'DataExport.dc.html']] },
  state: '{ from: null }', props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Owner: earlier exports' } },
  vals: `const MAP = ${JSON.stringify(MAP)}, TOP = ${JSON.stringify(TOP)};
      const start = this.props.state ?? 'Owner: earlier exports';
      const D = { none: false, load: '', dlg: false, code: '', busy: false, err: '', now: '', next: 'done', denied: false };
      const cur = s.from !== start ? Object.assign({}, D, MAP[start]) : s;
      const set = (n) => this.setState(Object.assign({}, cur, { from: start }, n));
      const NOTE = { run: 'Sending the file', done: '', gaps: '2 files missing', stop: 'Cancelled, connection lost, too slow or access ended', fail: 'Error on the server', none: 'The download never started' };
      const line = (at, by, k, files, size) => Object.assign({ at, by, note: NOTE[k], files, size, done: false, gaps: false, run: false, wait: false, stop: false, fail: false, none: false }, { [k]: true });
      const full = cur.now === 'done' || cur.now === 'gaps';
      const rows = [...(cur.now ? [line('30 Dec 2026, 10:12', 'mere.tane@example.com', cur.now, full ? (cur.now === 'gaps' ? '6,410' : '6,412') : '–', full ? '1.8 GB' : '–')] : []),
        ...(cur.none ? [] : [line('2 Nov 2026, 16:40', 'james.cole@example.com', 'done', '6,120', '1.7 GB'), line('2 Nov 2026, 16:05', 'james.cole@example.com', 'stop', '–', '–')])];
      const shown = !cur.load, NEXT = [['Works', 'done'], ['Files missing', 'gaps'], ['Download cancelled', 'stop'], ['Server error', 'fail'], ['Browser blocks it', 'none'], ['Wrong code', 'code'], ['Server busy', 'busy']];
      return { allowed: !cur.denied, denied: cur.denied, roleLine: cur.denied ? 'Admin' : 'Owner', rows, loading: cur.load === 'loading', loadFailed: cur.load === 'failed', hasRows: shown && rows.length > 0, noRows: shown && !rows.length, retry: () => set({ load: '' }),
        idle: cur.now !== 'run', running: cur.now === 'run', bRun: cur.now === 'run', bDone: cur.now === 'done', bGaps: cur.now === 'gaps', bStop: cur.now === 'stop', bFail: cur.now === 'fail', bNone: cur.now === 'none', doneText: '6,412 files, 1.8 GB. Open the ZIP once to check that your browser saved all of it.',
        dlg: cur.dlg, ready: !cur.busy, busy: cur.busy, code: cur.code, eCode: cur.err === 'code', okCode: cur.err !== 'code', eTop: !!TOP[cur.err], topTitle: (TOP[cur.err] || [''])[0], topText: (TOP[cur.err] || ['', ''])[1],
        open: () => set({ dlg: true, code: '', err: '', now: '' }), close: () => set({ dlg: false, err: '', busy: false }), type: (e) => set({ code: e.target.value.replace(/[^0-9]/g, '').slice(0, 6), err: '' }),
        go: () => cur.code.length !== 6 || cur.next === 'code' ? set({ err: 'code', next: 'done' }) : cur.next === 'busy' ? set({ err: 'busy', next: 'done' }) : set({ dlg: false, now: cur.next === 'none' ? 'none' : 'run' }), end: () => set({ now: cur.next }),
        nexts: NEXT.map(([label, k]) => ({ label, on: cur.next === k, line: cur.next === k ? '${T.accent}' : '${T.borderStrong}', fill: cur.next === k ? '${T.accentSoft}' : '#FFFFFF', ink: cur.next === k ? '${T.accent}' : '${T.text2}', pick: () => set({ next: k }) }))
      };`,
})
