// Slice 47: the new menu, dashboard tasks that open exactly the people they count, the candidate tabs, row clicks and the
// confirmations. One interactive board: the State tweak starts from a situation; the menu, rows and Browser Back all work.
import { T, badge, btn, card, row, alert, page, pageHead, link } from './build.mjs'
import { when, click } from './members-parts.mjs'
import { shell, tiles, tasks, title, tabs, focusBar, search, list, nameCell, nameOnly, dialogs, strip, muted, text } from './navigation-parts.mjs'

const bar = when('focused', focusBar) + when('open', tabs, true)
const dl = (rows) => `<dl style="margin: -8px 0 0">${rows.map(([l, v]) => row(l, v)).join('')}</dl>`
const crumb = (label, go) => `<nav aria-label="Breadcrumb" style="font-size: 13px; color: ${T.muted}"><a href="#" onClick="{{go.${go}}}">${label}</a> / {{thing}}</nav>`
const dashboard = `${pageHead({ title: 'Dashboard' })}${card({ title: 'Workforce', pad: false, body: tiles })}
<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(340px, 1fr)); gap: 20px; align-items: start">${card({ title: 'Onboarding', pad: false, body: tasks('onboarding') })}${card({ title: 'Contracts &amp; compliance', pad: false, body: tasks('compliance') })}</div>`
const next = `<span style="font-weight: {{r.weight}}; color: {{r.ink}}">{{r.next}}</span>`
const siteFilter = when('open', `<label style="font-size: 13px; display: flex; align-items: center; gap: 6px">Site<select onChange="{{on.site}}" value="{{site}}" style="height: 36px; border: 1px solid ${T.borderStrong}; border-radius: 6px; background: ${T.surface}; font: inherit"><option value="">All sites</option><option value="none">Not assigned</option></select></label>`, true)
const toggle = when('canManage', `${when('active', click('secondary', 'Deactivate', 'ask'), true)}${when('inactive', click('secondary', 'Reactivate', 'reactivate'))}`, true)
const state = `${when('active', badge('ok', 'Active'), true)}${when('inactive', badge('neutral', 'Inactive'))}`
const detail = (label, go, rows) => `${crumb(label, go)}${pageHead({ title: '{{thing}}', meta: state, actions: toggle })}${card({ title: 'Details', body: dl(rows) })}`
const employee = `${crumb('Employees', 'emp')}${pageHead({ title: '{{thing}}', meta: badge('ok', '{{status}}') })}
${when('owesHs', alert('warn', 'Site induction v3 is waiting for acknowledgement', '', `<a href="#hs-card" style="font-weight: 600">Go to H&amp;S documents</a>`))}
${card({ title: 'Site assignments', body: text('{{siteText}}') })}
${card({ id: 'hs-card', title: 'H&S documents', body: `<div style="display: flex; flex-direction: column; gap: 12px">${when('canManage', `<div style="display: flex; gap: 8px">${click('secondary', 'Copy new link', 'askCopy', { size: 'sm' })}${click('secondary', 'Email link', 'askMail', { size: 'sm' })}</div>`, true)}${when('copied', alert('ok', 'New link created', 'https://hr.example.co.nz/hs/4Rt8… It cannot be shown again.'))}${when('mailed', alert('ok', 'Link email queued', 'You can follow it in the Email log.'))}${dl([['Site induction v3', '{{hsText}}']])}</div>` })}`
const candidate = `${crumb('Candidates', 'cand')}${pageHead({ title: '{{thing}}', meta: badge('warn', '{{status}}') })}${card({ title: 'Candidate', body: dl([['Next step', '{{nextText}}'], ['Job role', 'Warehouse assistant']]) })}`

const C = [['Tama Rewi', 'Invited', 1], ['Ella Hart', 'Pending review'], ['Jack O’Brien', 'Pending review'], ['Kiri Moana', 'Pending review'], ['Zoe Clarke', 'Ready for activation'], ['Oliver Reid', 'Contract ready', 1], ['Hana Kato', 'Contract ready'], ['Maya Singh', 'Contract signed'], ['Ava Morgan', 'Invited'], ['Priya Sharma', 'Active'], ['Josh King', 'Closed']]
const E = [['Sam Patel', 'Active', 'Penrose Depot', 'visa hs'], ['Aroha Ngata', 'Offboarding', 'Penrose Depot', 'visa day'], ['Mere Tipene', 'Offboarding', 'Wiri Cold Store', ''], ['Liam Chen', 'Active', 'Penrose Depot', 'contract'], ['Tom Williams', 'Active', 'Wiri Cold Store', 'hs'], ['Daniel Kim', 'Active', '', 'contract hs'], ['Ana Lemalu', 'Active', '', 'hs'], ['Lucas Nguyen', 'Active', 'Wiri Cold Store', ''], ['Noah Baker', 'Inactive', '', '']]
const MAP = {
  Dashboard: {}, 'Task with several people': { scr: 'emp', focus: 'visa' }, 'Task with nobody left': { scr: 'emp', focus: 'visa', solved: true }, 'Expired links': { scr: 'cand', focus: 'expired' },
  'Candidates: in progress': { scr: 'cand' }, 'Candidates: needs you': { scr: 'cand', tab: 'Needs you' }, 'Candidates: search without result': { scr: 'cand', q: 'xyz' }, 'Employees': { scr: 'emp' }, 'Employees: not assigned': { scr: 'emp', tab: 'Active', site: 'none' },
  'Sites with inactive': { scr: 'sites', showOff: true }, 'Site': { scr: 'site', thing: 'Penrose Depot' }, 'Site: deactivate': { scr: 'site', thing: 'Penrose Depot', dlg: 'site' }, 'Site: nobody assigned': { scr: 'site', thing: 'Albany Yard', dlg: 'site' }, 'Site: number changed': { scr: 'site', thing: 'Penrose Depot', dlg: 'site', extra: 1, moved: true },
  'Contract template: deactivate': { scr: 'tplOne', thing: 'Casual agreement', dlg: 'tpl' }, 'H&S document: deactivate': { scr: 'hsOne', thing: 'Site induction', dlg: 'hs' }, 'Deactivate: failed': { scr: 'hsOne', thing: 'Site induction', dlg: 'hs', failed: true }, 'Deactivate: saving': { scr: 'tplOne', thing: 'Casual agreement', dlg: 'tpl', busy: true },
  'Employee: H&S link': { scr: 'empOne', thing: 'Sam Patel' }, 'H&S link: copy': { scr: 'empOne', thing: 'Sam Patel', dlg: 'copy' }, 'H&S link: email': { scr: 'empOne', thing: 'Sam Patel', dlg: 'mail' }, 'Read-only member': { access: 'read' }, 'Old address with a status': { scr: 'cand', focus: 'Contract ready' },
}
page({
  file: 'Navigation.dc.html', title: 'Navigation and dashboard links', h: 1000, props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Dashboard' } }, state: '{ from: null }',
  bare: shell(`${strip}
${when('sDash', dashboard, true)}
${when('sCand', title('Candidates') + list(bar, search('Search candidates'), ['Name', 'Status', 'Next step'], [nameCell, '{{r.status}}', next], '{{emptyText}}'))}
${when('sEmp', title('Employees') + list(bar, search('Search employees') + siteFilter, ['Name', 'Status', 'Sites'], [nameCell, '{{r.status}}', '{{r.site}}'], '{{emptyText}}'))}
${when('sSites', title('Sites') + list('', search('Search sites') + `<label style="display: flex; align-items: center; gap: 6px"><input type="checkbox" checked="{{showOff}}" onChange="{{on.showOff}}">Show inactive</label>`, ['Name', 'Status', 'Actions'], [nameOnly, '{{r.status}}', when('canManage', `<button type="button" class="btn-ghost" aria-label="Edit {{r.name}}" onClick="{{r.edit}}" style="height: 32px; padding: 0 10px; border: none; background: transparent; font: inherit; cursor: pointer">Edit</button>`, true)], 'No sites match your search.') + when('edited', alert('info', 'Edit opens its form', 'It does not open the site page.')))}
${when('sTpl', title('Contract templates') + list('', '', ['Title', 'Status'], [nameOnly, '{{r.status}}'], 'No contract templates yet.'))}
${when('sHs', title('H&amp;S documents') + list('', '', ['Title', 'Status'], [nameOnly, '{{r.status}}'], 'No H&amp;S documents yet.'))}
${when('sLog', pageHead({ title: 'Email log' }) + card({ title: 'Failed · 1', body: dl([['H&S link', 'Tom Williams · the address was refused']]) }) + muted('Rows have no page of their own, so they are not clickable.'))}
${when('sSite', detail('Sites', 'sites', [['People assigned', '{{assigned}}']]))}${when('sTplOne', detail('Contract templates', 'tpl', [['Latest version', 'v4']]))}${when('sHsOne', detail('H&amp;S documents', 'hs', [['Current version', 'v3'], ['Pending', '4']]))}
${when('sEmpOne', employee)}${when('sCandOne', candidate)}
${dialogs}`),
  vals: `const MAP = ${JSON.stringify(MAP)}, C = ${JSON.stringify(C)}, E = ${JSON.stringify(E)};
      const start = this.props.state ?? 'Dashboard';
      const D = { scr: 'dash', tab: '', focus: '', q: '', site: '', thing: '', showOff: false, access: 'full', next: 'ok', dlg: '', busy: false, failed: false, moved: false, extra: 0, off: ['Old Yard'], solved: false, copied: false, mailed: false, edited: false, past: [] };
      const cur = s.from !== start ? Object.assign({}, D, MAP[start]) : s;
      const set = (n) => this.setState(Object.assign({}, cur, { from: start }, n));
      const place = () => ({ scr: cur.scr, tab: cur.tab, focus: cur.focus, q: cur.q, site: cur.site, thing: cur.thing, showOff: cur.showOff });
      const go = (scr, n) => (e) => { if (e && e.preventDefault) { e.preventDefault(); e.stopPropagation(); }
        set(Object.assign({ scr, tab: '', focus: '', q: '', site: '', thing: '', showOff: false, dlg: '', failed: false, copied: false, mailed: false, edited: false, past: cur.past.concat([place()]) }, n)); };
      const full = cur.access === 'full', scr = cur.scr, ini = (n) => n.split(' ').map((p) => p[0]).join('');
      const has = (e, k) => e[3].split(' ').includes(k) && !(k === 'visa' && cur.solved);
      const fin = (c) => c[1] === 'Active' || c[1] === 'Closed', needs = (c) => !fin(c) && (!!c[2] || c[1] === 'Pending review' || c[1] === 'Ready for activation');
      const NEXT = { 'Pending review': 'Review details', 'Ready for activation': 'Activate worker', Invited: 'Waiting for details', 'Contract ready': 'Waiting for signature', 'Contract signed': 'Waiting for H&S induction', Active: 'Done', Closed: 'Closed' };
      const nextOf = (c) => c[2] ? 'Send a new link' : NEXT[c[1]];
      const TAB = scr === 'cand' ? { 'In progress': (c) => !fin(c), 'Needs you': needs, 'Waiting on candidate': (c) => !fin(c) && !needs(c), Finished: fin } : { Current: (e) => e[1] !== 'Inactive', Active: (e) => e[1] === 'Active', Offboarding: (e) => e[1] === 'Offboarding', Inactive: (e) => e[1] === 'Inactive' };
      const FOCUS = { visa: ['Work visa expired', (e) => has(e, 'visa')], day: ['Last day has passed', (e) => has(e, 'day')], contract: ['Contract awaiting signature', (e) => has(e, 'contract')], hs: ['H&S acknowledgement outstanding', (e) => has(e, 'hs')], expired: ['Onboarding link expired', (c) => !!c[2]] };
      const focus = cur.focus ? FOCUS[cur.focus] || [cur.focus, (c) => c[1] === cur.focus] : null;
      const tab = cur.tab || Object.keys(TAB)[0], found = (x) => x[0].toLowerCase().includes(cur.q.trim().toLowerCase()) && (scr !== 'emp' || cur.site !== 'none' || !x[2]);
      const base = (scr === 'cand' ? C : E).filter(found);
      const inactive = (n) => cur.off.includes(n), named = (names, one) => names.filter((n) => scr !== 'sites' || ((cur.showOff || !inactive(n)) && n.toLowerCase().includes(cur.q.trim().toLowerCase()))).map((name) => ({ name, status: inactive(name) ? 'Inactive' : 'Active', open: go(one, { thing: name }), edit: (e) => { e.stopPropagation(); set({ edited: true }); } }));
      const rows = scr === 'sites' ? named(['Penrose Depot', 'Wiri Cold Store', 'Albany Yard', 'Old Yard'], 'site') : scr === 'tpl' ? named(['Casual agreement', 'Permanent agreement'], 'tplOne') : scr === 'hs' ? named(['Site induction', 'Forklift safety'], 'hsOne')
        : base.filter(focus ? focus[1] : TAB[tab]).map((x) => scr === 'cand' ? { name: x[0], ini: ini(x[0]), status: x[1], next: nextOf(x), weight: needs(x) ? 600 : 400, ink: needs(x) ? '${T.accent}' : '${T.muted}', open: go('candOne', { thing: x[0] }) } : { name: x[0], ini: ini(x[0]), status: x[1], site: x[2] || 'Not assigned', open: go('empOne', { thing: x[0] }) });
      const task = (kind, name, list, one, key, bad, note) => { const hit = list.filter(FOCUS[key] ? FOCUS[key][1] : (c) => c[1] === key), names = hit.map((x) => x[0]);
        return { n: hit.length, title: name, names: names.slice(0, 3).join(', ') + (names.length > 3 ? ' and ' + (names.length - 3) + ' more' : '') + (note || ''), tag: bad ? 'Overdue' : '', line: bad ? '${T.bad[2]}' : '${T.warn[2]}', fill: bad ? '${T.bad[1]}' : '${T.warn[1]}', ink: bad ? '${T.bad[0]}' : '${T.warn[0]}', open: hit.length === 1 ? go(one, { thing: names[0] }) : go(kind, { focus: key }) }; };
      const count = (f) => E.filter(f).length, some = (t) => t.n > 0;
      const opts = (list, on, fn) => list.map(([label, v]) => ({ label, on: on === v, line: on === v ? '${T.accent}' : '${T.borderStrong}', fill: on === v ? '${T.accentSoft}' : '#FFFFFF', ink: on === v ? '${T.accent}' : '${T.text2}', pick: () => fn(v) }));
      const person = E.find((e) => e[0] === cur.thing) || E[0], cand = C.find((c) => c[0] === cur.thing) || C[0], n = E.filter((e) => e[2] === cur.thing).length + cur.extra, isOff = inactive(cur.thing), people = n + (n === 1 ? ' current assignment' : ' current assignments');
      const NAMES = { dash: 'Dashboard', cand: 'Candidates', emp: 'Employees', sites: 'Sites', tpl: 'Contract templates', hs: 'H&S documents', log: 'Email log' };
      const KEY = { visa: 'visa-expired', day: 'last-day-passed', contract: 'contract-unsigned', hs: 'hs-outstanding', expired: 'link-expired' }, TABKEY = { 'Needs you': 'needs-you', 'Waiting on candidate': 'waiting', Finished: 'finished', Offboarding: 'OffboardingInProgress' };
      const PATH = { dash: '', cand: '/candidates', emp: '/employees', sites: '/sites', tpl: '/contracts', hs: '/hs-documents', log: '/email-outbox?status=Failed', site: '/sites/…', tplOne: '/contracts/…', hsOne: '/hs-documents/…', empOne: '/employees/…', candOne: '/candidates/…' };
      const query = [cur.focus && (KEY[cur.focus] ? 'task=' + KEY[cur.focus] : 'status=' + cur.focus.replace(/ (.)/, (m, a) => a.toUpperCase())), cur.tab && (scr === 'cand' ? 'tab=' : 'status=') + (TABKEY[cur.tab] || cur.tab), cur.site && 'site=' + cur.site, cur.showOff && 'inactive=true'].filter(Boolean).join('&');
      const area = { site: 'sites', tplOne: 'tpl', hsOne: 'hs', empOne: 'emp', candOne: 'cand' }[scr] || scr, bg = {}, to = {};
      Object.keys(NAMES).forEach((k) => { bg[k] = k === area ? '#FFFFFF' : 'transparent'; to[k] = go(k); });
      const ask = (dlg) => () => set({ dlg, failed: false, moved: false, copied: false, mailed: false });
      return { sDash: scr === 'dash', sCand: scr === 'cand', sEmp: scr === 'emp', sSites: scr === 'sites', sTpl: scr === 'tpl', sHs: scr === 'hs', sLog: scr === 'log', sSite: scr === 'site', sTplOne: scr === 'tplOne', sHsOne: scr === 'hsOne', sEmpOne: scr === 'empOne', sCandOne: scr === 'candOne',
        go: to, bg, needs: C.filter(needs).length, rows, total: rows.length, some: rows.length > 0, none: rows.length === 0, focused: !!focus, open: !focus, focus: focus ? focus[0] : '', emptyText: cur.q ? 'Nobody matches your search.' : focus ? 'Nobody is on this list any more.' : 'Nobody here.', clear: () => set({ focus: '', tab: '' }),
        tabs: Object.keys(TAB).map((k) => ({ label: k, n: base.filter(TAB[k]).length, on: k === tab, line: k === tab ? '${T.accent}' : 'transparent', ink: k === tab ? '${T.text}' : '${T.text2}', tone: k === 'Needs you' ? '${T.warn[0]}' : '${T.muted}', pick: () => set({ tab: k === Object.keys(TAB)[0] ? '' : k }) })),
        tiles: [{ label: 'Active', n: count((e) => e[1] === 'Active'), sub: 'Across 2 sites', open: go('emp', { tab: 'Active' }) }, { label: 'Onboarding', n: C.filter((c) => !fin(c)).length, sub: 'Start 5–18 Jan', open: go('cand') }, { label: 'Offboarding', n: count((e) => e[1] === 'Offboarding'), sub: 'Aroha Ngata · last day 23 Dec', open: go('emp', { tab: 'Offboarding' }) }, { label: 'Not assigned to a site', n: count((e) => e[1] === 'Active' && !e[2]), sub: 'Needs a site', open: go('emp', { tab: 'Active', site: 'none' }) }],
        onboarding: [task('cand', 'Onboarding link expired', C, 'candOne', 'expired', true), task('cand', 'Candidates to review', C, 'candOne', 'Pending review'), task('cand', 'Ready to activate', C, 'candOne', 'Ready for activation')].filter(some),
        compliance: [full && task('emp', 'Work visa expired', E, 'empOne', 'visa', true), task('emp', 'Last day has passed', E, 'empOne', 'day', true, ' · since 23 Dec 2026'), { n: 1, title: 'Email failed to send', names: 'Tom Williams · H&S link', tag: 'Overdue', line: '${T.bad[2]}', fill: '${T.bad[1]}', ink: '${T.bad[0]}', open: go('log') }, task('emp', 'Contracts awaiting signature', E, 'empOne', 'contract'), task('emp', 'H&S acknowledgements outstanding', E, 'empOne', 'hs', false, ' · Site induction v3')].filter((t) => t && some(t)),
        q: cur.q, site: cur.site, showOff: cur.showOff, on: { q: (e) => set({ q: e.target.value }), site: (e) => set({ site: e.target.value }), showOff: () => set({ showOff: !cur.showOff }) }, edited: cur.edited,
        thing: cur.thing, active: !isOff, inactive: isOff, canManage: full, people, assigned: isOff ? 0 : n, hasPeople: n > 0, noPeople: n === 0, siteAction: n > 0 ? 'Deactivate and end assignments' : 'Deactivate',
        status: scr === 'candOne' ? cand[1] : person[1], nextText: nextOf(cand), siteText: person[2] || 'Not assigned to a site', owesHs: has(person, 'hs'), hsText: has(person, 'hs') ? 'Pending' : 'Acknowledged', copied: cur.copied, mailed: cur.mailed,
        ask: ask({ site: 'site', tplOne: 'tpl', hsOne: 'hs' }[scr] || ''), askCopy: ask('copy'), askMail: ask('mail'), reactivate: () => set({ off: cur.off.filter((x) => x !== cur.thing) }), close: () => set({ dlg: '', failed: false, moved: false, busy: false }),
        dSite: cur.dlg === 'site', dTpl: cur.dlg === 'tpl', dHs: cur.dlg === 'hs', dCopy: cur.dlg === 'copy', dMail: cur.dlg === 'mail', failed: cur.failed, moved: cur.moved, busy: cur.busy, idle: !cur.busy,
        act: () => cur.next === 'fail' ? set({ failed: true, moved: false, next: 'ok' }) : cur.next === 'more' && cur.dlg === 'site' ? set({ moved: true, failed: false, extra: cur.extra + 1, next: 'ok' }) : cur.dlg === 'copy' ? set({ dlg: '', copied: true }) : cur.dlg === 'mail' ? set({ dlg: '', mailed: true }) : set({ dlg: '', extra: 0, failed: false, moved: false, off: cur.off.concat([cur.thing]) }),
        docTitle: (cur.thing || NAMES[scr]) + ' · CoreSuite', url: '/app' + PATH[scr] + (query ? '?' + query : ''), canBack: cur.past.length > 0, back: () => set(Object.assign({ dlg: '', past: cur.past.slice(0, -1) }, cur.past[cur.past.length - 1])),
        access: opts([['Full access', 'full'], ['Read only', 'read']], cur.access, (v) => set({ access: v })), nexts: opts([['Works', 'ok'], ['Fails', 'fail'], ['Someone is assigned meanwhile', 'more']], cur.next, (v) => set({ next: v }))
      };`,
})
