// Slice 60: deleting a company that has left: the card and the dialog on the company page, the waiting period, the list of
// deleted companies, and what the members of a leaving company see. One interactive board: the State tweak starts from a
// situation, the strip decides how the next attempt ends.
import { T, btn, badge, card, alert, empty, fieldGrid, input, select, pageHead, page } from './build.mjs'
import { when, click } from './members-parts.mjs'
import { shell, off } from './platform-parts.mjs'

const text = (t) => `<p style="margin: 0; color: ${T.text2}">${t}</p>`
const small = (t) => `<span style="font-size: 12px; line-height: 18px; color: ${T.muted}">${t}</span>`
const li = (t) => `<li style="margin: 0 0 4px">${t}</li>`
const list = (items) => `<ul style="margin: 0; padding-left: 18px; color: ${T.text2}">${items.map(li).join('')}</ul>`
const stack = (gap, body) => `<div style="display: flex; flex-direction: column; align-items: flex-start; gap: ${gap}px">${body}</div>`
const full = (html) => `<div style="width: 100%">${html}</div>`

// ---------- the company page of the platform ----------
const status = `${when('open', badge('ok', 'Active'), true)}${when('leaving', badge('warn', 'Leaving'))}`
const summary = card({ title: 'Summary', body: fieldGrid([['Status', status], ['Last day', 'No end date'], ['Created', '2 Sep 2026'], ['Members', '3'], ['Company id', '<span style="overflow-wrap: anywhere">0198c2d4-71aa-7c10-9d02-5b1f0c6e8a11</span>']], 2) })
const danger = card({ title: 'Delete this company', body: stack(12, `${text('For a company that has left. Its members can no longer work in CoreSuite; for 90 days its owners can still export the data, and you can cancel. Then everything is deleted for good.')}${click('danger', 'Delete company', 'openDelete')}`) })
const leavingBox = alert('warn', 'This company is deleted on 30 March 2027', 'Reason: the company asked for it. Asked for on 30 December 2026. Until then its owners can export the data; nobody can change anything.', click('secondary', 'Cancel the deletion', 'openCancel'))
const heldBox = alert('bad', 'The deletion of this company is on hold', 'A backup from the waiting period was restored. The request may have been cancelled after that backup, so the company stays closed and is not deleted. Cancel the request; if the company really leaves, ask for its deletion again.', click('secondary', 'Cancel the deletion', 'openCancel'))
const first = card({ title: 'Delete this company', body: text('The first company of this installation cannot be deleted.') })
const company = `${when('stale', alert('bad', 'This company was changed by someone else', 'Reload to see the current details.', click('secondary', 'Reload', 'reload')))}${when('flash', alert('ok', '{{flashTitle}}', '{{flashText}}'))}${when('dated', leavingBox)}${when('held', heldBox)}
${pageHead({ crumbs: [['Companies', '#'], ['Summit Staffing']], title: 'Summit Staffing', meta: status, actions: when('open', `${btn('secondary', 'Rename')}${btn('secondary', 'Change status')}${btn('secondary', 'Change last day')}`, true) })}
${summary}${when('canDelete', danger, true)}${when('isFirst', first)}`

// ---------- the list of deleted companies ----------
const th = (t, w) => `<th scope="col" style="width: ${w}%; padding: 8px 12px; font-size: 12px; font-weight: 500; color: ${T.muted}; background: ${T.subtle}; border-bottom: 1px solid ${T.border}; text-align: left">${t}</th>`
const td = (inner) => `<td style="padding: 10px 12px; color: ${T.text2}; border-bottom: 1px solid #F1F0EC; vertical-align: top; overflow-wrap: anywhere">${inner}</td>`
const what = `<details><summary style="cursor: pointer">{{r.rows}} rows, {{r.files}} files</summary><div style="padding-top: 6px">${small('Employees 214, candidates 260, agreements 231, history 9,120, … Deleted by account 0197aa10-…-41c2.')}</div></details>`
const table = `<div style="overflow-x: auto"><table class="t" style="width: 100%; min-width: 760px; font-size: 14px"><thead><tr>${th('Company id', 28)}${th('Reason', 20)}${th('Asked for', 13)}${th('Deleted', 13)}${th('What', 26)}</tr></thead><tbody><sc-for list="{{rows}}" as="r" hint-placeholder-count="2"><tr>${td('{{r.id}}')}${td('{{r.reason}}')}${td('{{r.asked}}')}${td('{{r.deleted}}')}${td(`${what}${when('r.left', stack(4, `${badge('warn', '3 files left')}${small('They are tried again every few minutes.')}`))}`)}</tr></sc-for></tbody></table></div>`
const reach = `<div style="padding: 16px 20px; border-top: 1px solid ${T.border}"><div style="font-weight: 600; margin-bottom: 6px">What a deletion does not reach</div>${list(['Backups made before it. They are encrypted and are removed after about 6 months. A company from a restored backup is deleted again.', 'Emails that were already sent, some with signed agreements.', 'Technical logs with ids: 7 days, or until they are full.', 'Parts of uploads that broke off. No record says whose they are.'])}</div>`
const deleted = card({ title: 'Deleted companies', aside: small('Nobody can change or delete this list.'), pad: false,
  body: `${when('loading', `<p role="status" style="margin: 0; padding: 24px 20px; color: ${T.muted}">Loading deleted companies…</p>`)}${when('loadFailed', `<div style="padding: 16px 20px">${alert('bad', 'The deleted companies could not be loaded', 'Check your connection and try again.', click('secondary', 'Try again', 'retry', { size: 'sm' }))}</div>`)}${when('hasRows', table + reach, true)}${when('noRows', empty('No deleted companies', 'A company appears here once its data was deleted.'))}` })
const co = (name, state, day) => `<tr>${td(`<span style="font-weight: 500; color: ${T.text}">${name}</span>`)}${td(state)}${td(day)}</tr>`
const living = card({ title: 'Companies', pad: false, body: `<div style="overflow-x: auto"><table class="t" style="width: 100%; min-width: 620px; font-size: 14px"><thead><tr>${th('Name', 40)}${th('Status', 30)}${th('Last day', 30)}</tr></thead><tbody>${co('Harbour Crew', badge('ok', 'Active'), 'No end date')}${co('Summit Staffing', badge('warn', 'Leaving'), 'Deleted on 30 Mar 2027')}${co('Coastal Hire', badge('warn', 'Leaving'), 'Deletion on hold')}</tbody></table></div>` })
const companies = `${pageHead({ title: 'Companies' })}${living}${deleted}`

// ---------- dialogs ----------
const dialog = (hole, id, title, body, footer) => when(hole, `<div style="position: fixed; inset: 0; z-index: 20; background: rgba(28, 36, 51, 0.32); display: flex; align-items: center; justify-content: center"><div role="dialog" aria-modal="true" aria-labelledby="${id}" style="width: 500px; max-width: calc(100% - 32px); max-height: 90vh; overflow: auto; box-sizing: border-box; background: ${T.surface}; border-radius: 12px; padding: 24px; display: flex; flex-direction: column; gap: 16px"><h2 id="${id}" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">${title}</h2>${body}<div style="display: flex; justify-content: flex-end; gap: 8px">${footer}</div></div></div>`)
const field = (hole, label, error, attrs) => ['', error].map((e, i) => when(i ? `e${hole}` : `ok${hole}`, input(label, `{{v${hole}}}`, e ? { error: e } : {}).replace('<input', `<input ${attrs} onInput="{{type${hole}}}"`), !i)).join('')
const REASONS = ['Choose a reason', 'The company asked for it', 'The contract ended', 'The trial was not continued', 'Made by mistake or for a test']
const deleteBody = `${text('The company closes now for everyone. On <b>30 March 2027</b> its people, agreements, files, emails, members and history are deleted. That cannot be undone.')}
${fieldGrid([['Company', 'Summit Staffing'], ['Company id', '0198c2d4-71aa-7c10-9d02-5b1f0c6e8a11'], ['Created', '2 Sep 2026'], ['Members', '3']], 2)}
${when('eTop', alert('bad', '{{topTitle}}', '{{topText}}'))}
${when('okReason', select('Reason', REASONS), true)}${when('eReason', select('Reason', REASONS, { hint: `<span style="color: ${T.bad[0]}">Choose a reason.</span>` }))}
${field('Name', 'Type the company name to confirm: Summit Staffing', 'This is not the name of the company.', 'autocomplete="off"')}
${field('Code', '6-digit code of your authenticator app', 'This code is wrong or was used already. Wait for the next one and try again.', 'inputmode="numeric" autocomplete="one-time-code"')}
${small('We email every member the date and how an owner can export the data.')}
${when('busy', `<p role="status" style="margin: 0; font-size: 13px; color: ${T.muted}">Checking the code…</p>`)}`
const dialogs = dialog('dDelete', 'del-title', 'Delete Summit Staffing?', deleteBody, `${when('ready', click('secondary', 'Keep the company', 'close') + click('danger', 'Close and delete in 90 days', 'go'), true)}${when('busy', off(btn('secondary', 'Keep the company')) + off(btn('danger', 'Close and delete in 90 days')))}`)
  + dialog('dCancel', 'can-title', 'Cancel the deletion?', `${text('The company opens again as it was before: Active, no end date. We email every member. If it is open then, emails that waited are sent.')}${when('eGone', alert('bad', 'This company was already deleted', 'It is on the list of deleted companies.'))}${when('eBusy', alert('bad', 'The deletion could not be cancelled', 'It may be running right now. Try again.'))}`, `${click('secondary', 'Go back', 'close')}${click('primary', 'Cancel the deletion', 'undo')}`)

// ---------- the members of a leaving company ----------
const memberPage = (body) => `<section style="max-width: 760px; margin: 24px auto; width: 100%; display: flex; flex-direction: column; gap: 20px"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Summit Staffing is leaving CoreSuite</h1>${body}</section>`
const wrong = text('Is this a mistake? Contact your CoreSuite provider: the deletion can still be cancelled.')
const onHold = alert('warn', 'The deletion is on hold', 'Your CoreSuite provider decides whether the company is deleted. Nobody can change anything meanwhile.')
const owner = memberPage(`${when('dayKnown', alert('warn', 'All data is deleted on 30 March 2027', 'Export it before then. Nobody can change anything any more. Your company must keep its employment records itself.'), true)}${when('held', onHold)}${card({ title: 'All data and files of your company', body: stack(12, `${text('The same page as Export data, with the list of earlier exports below it.')}${btn('primary', 'Export data')}`) })}${wrong}`)
const member = memberPage(`${when('dayKnown', text('All its data is deleted on 30 March 2027. Until then an owner of your company can export it. Nobody can work in it any more.'), true)}${when('held', onHold)}${wrong}${full(btn('secondary', 'Check again'))}`)

const NEXT = [['Works', 'ok'], ['Wrong name', 'name'], ['Wrong code', 'code'], ['Account locked', 'locked'], ['Someone else changed it', 'stale']]
const strip = `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; padding: 8px 12px; border: 1px dashed ${T.borderStrong}; border-radius: ${T.r.card}; font-size: 12px; color: ${T.muted}"><span style="font-weight: 600">Prototype only</span><span>Next attempt</span><sc-for list="{{nexts}}" as="o" hint-placeholder-count="3"><button type="button" aria-pressed="{{o.on}}" onClick="{{o.pick}}" style="height: 28px; padding: 0 10px; border: 1px solid {{o.line}}; border-radius: ${T.r.pill}; background: {{o.fill}}; color: {{o.ink}}; font: inherit; font-size: 12px; cursor: pointer">{{o.label}}</button></sc-for></div>`

const MAP = {
  'Company page': {}, 'Delete: dialog': { dlg: 'delete' }, 'Delete: no reason': { dlg: 'delete', err: 'reason' }, 'Delete: wrong name': { dlg: 'delete', err: 'name' }, 'Delete: wrong or used code': { dlg: 'delete', err: 'code' },
  'Delete: account locked': { dlg: 'delete', err: 'locked' }, 'Delete: checking the code': { dlg: 'delete', busy: true }, 'Someone else changed it': { stale: true },
  'Leaving': { leaving: true }, 'Cancel the deletion': { leaving: true, dlg: 'cancel' }, 'Cancel: already deleted': { leaving: true, dlg: 'cancel', err: 'gone' }, 'Cancel: try again': { leaving: true, dlg: 'cancel', err: 'tryAgain' }, 'On hold after a restore': { leaving: true, held: true }, 'First company: not possible': { first: true },
  'Deleted companies': { view: 'list' }, 'Deleted companies: files left': { view: 'list', left: true }, 'Deleted companies: none': { view: 'list', none: true },
  'Deleted companies: loading': { view: 'list', load: 'loading' }, 'Deleted companies: could not be loaded': { view: 'list', load: 'failed' },
  'Owner of a leaving company': { view: 'owner' }, 'Member of a leaving company': { view: 'member' }, 'Owner, deletion on hold': { view: 'owner', held: true }, 'Member, deletion on hold': { view: 'member', held: true },
}
page({
  file: 'CompanyDeletion.dc.html', title: 'Deleting a company', active: 'dashboard', main: '', h: 1000, role: 'Owner',
  outside: shell(`${strip}${when('vCompany', company, true)}${when('vList', companies)}${when('vOwner', owner)}${when('vMember', member)}${dialogs}`),
  state: '{ from: null }', props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Company page' } },
  vals: `const MAP = ${JSON.stringify(MAP)};
      const start = this.props.state ?? 'Company page';
      const D = { view: 'company', dlg: '', err: '', busy: false, leaving: false, held: false, first: false, stale: false, left: false, none: false, load: '', flash: '', flashText: '', name: '', code: '', next: 'ok' };
      const cur = s.from !== start ? Object.assign({}, D, MAP[start]) : s;
      const set = (n) => this.setState(Object.assign({}, cur, { from: start, flash: '', stale: false }, n));
      const shown = !cur.load && !cur.none;
      const rows = [{ id: '0198b7c0-1f3e-7a55-8c21-d0a4e7719b02', reason: 'The company asked for it', asked: '4 Aug 2026', deleted: '2 Nov 2026', rows: '14,302', files: '1,120', left: cur.left }, { id: '01989a11-52d0-7e9b-b0c7-3f6a9d2e4c10', reason: 'Made by mistake or for a test', asked: '1 Jul 2026', deleted: '29 Sep 2026', rows: '41', files: '0', left: false }];
      return { closed: true, member: false, vCompany: cur.view === 'company', vList: cur.view === 'list', vOwner: cur.view === 'owner', vMember: cur.view === 'member',
        open: !cur.leaving, leaving: cur.leaving, dated: cur.leaving && !cur.held, held: cur.held, isFirst: cur.first, canDelete: !cur.leaving && !cur.first, stale: cur.stale, flash: !!cur.flash, flashTitle: cur.flash, flashText: cur.flashText,
        rows, hasRows: shown, noRows: !cur.load && cur.none, loading: cur.load === 'loading', loadFailed: cur.load === 'failed', retry: () => set({ load: '' }),
        dDelete: cur.dlg === 'delete', dCancel: cur.dlg === 'cancel', busy: cur.busy, ready: !cur.busy, dayKnown: !cur.held, eReason: cur.err === 'reason', okReason: cur.err !== 'reason', eGone: cur.err === 'gone', eBusy: cur.err === 'tryAgain', eName: cur.err === 'name', okName: cur.err !== 'name', eCode: cur.err === 'code', okCode: cur.err !== 'code',
        eTop: cur.err === 'locked', topTitle: 'Too many wrong codes', topText: 'Your account is locked for 5 minutes. Try again after that.', vName: cur.name, vCode: cur.code,
        typeName: (e) => set({ name: e.target.value, err: '' }), typeCode: (e) => set({ code: e.target.value, err: '' }),
        openDelete: () => set({ dlg: 'delete', err: '', name: '', code: '' }), openCancel: () => set({ dlg: 'cancel' }), close: () => set({ dlg: '', err: '', busy: false }), reload: () => set({}),
        go: () => cur.next === 'stale' ? set({ dlg: '', stale: true, next: 'ok' }) : cur.next !== 'ok' ? set({ err: cur.next, next: 'ok' }) : set({ dlg: '', err: '', leaving: true, flash: 'The company is closed', flashText: 'Its data is deleted on 30 March 2027. We email its members.' }),
        undo: () => set({ dlg: '', leaving: false, held: false, flash: 'The deletion is cancelled', flashText: 'Summit Staffing is open again, as it was before.' }),
        nexts: ${JSON.stringify(NEXT)}.map(([label, k]) => ({ label, on: cur.next === k, line: cur.next === k ? '${T.accent}' : '${T.borderStrong}', fill: cur.next === k ? '${T.accentSoft}' : '#FFFFFF', ink: cur.next === k ? '${T.accent}' : '${T.text2}', pick: () => set({ next: k }) }))
      };`,
})
