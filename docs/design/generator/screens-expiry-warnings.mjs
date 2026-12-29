// Slice 56: expiry warnings. One interactive board: the State tweak starts from a situation; the tasks, the filtered list, the
// dialog and what a save changes in all of them work.
import { page } from './build.mjs'
import { when } from './members-parts.mjs'
import { list, focusBar, nameCell, title } from './navigation-parts.mjs'
import { employee, dialogs, dashboard, imported, strip } from './expiry-parts.mjs'

const MAP = {
  Dashboard: {}, 'Dashboard: no access to personal details': { access: 'limited' }, 'List: expires within 90 days': { scr: 'list', task: 'soon' }, 'List: not recorded': { scr: 'list', task: 'missing' }, 'List: nobody left': { scr: 'list', task: 'expired', people: 'solved' },
  'Employee: nothing recorded': { scr: 'emp', who: 2 }, 'Employee: expires soon': { scr: 'emp', who: 0 }, 'Employee: expired': { scr: 'emp', who: 1 }, 'Employee: no access to personal details': { scr: 'emp', who: 0, access: 'limited' },
  'Edit: nothing recorded': { scr: 'emp', who: 2, dlg: true }, 'Edit: renewed visa': { scr: 'emp', who: 0, dlg: true, status: 'Work visa', date: '2029-02-20' }, 'Edit: loading': { scr: 'emp', who: 0, dlg: true, load: 'loading' }, 'Edit: could not be loaded': { scr: 'emp', who: 0, dlg: true, load: 'failed' },
  'Edit: date missing': { scr: 'emp', who: 2, dlg: true, status: 'Work visa', err: 'none' }, 'Edit: wrong year': { scr: 'emp', who: 2, dlg: true, status: 'Work visa', date: '2062-03-01', err: 'far' }, 'Edit: date has passed': { scr: 'emp', who: 2, dlg: true, status: 'Student visa', date: '2026-11-30' },
  'Edit: saving': { scr: 'emp', who: 2, dlg: true, status: 'New Zealand citizen', busy: true }, 'Edit: failed': { scr: 'emp', who: 2, dlg: true, status: 'New Zealand citizen', err: 'server' }, 'Edit: permission taken away': { scr: 'emp', who: 2, dlg: true, status: 'New Zealand citizen', err: 'refused' }, 'Edit: discard?': { scr: 'emp', who: 0, dlg: true, status: 'Work visa', date: '2029-02-20', ask: true }, 'Changed by someone else': { scr: 'emp', who: 0, clash: true }, 'After an import': { scr: 'import' },
}
page({
  file: 'ExpiryWarnings.dc.html', title: 'Expiry warnings', active: 'employees', h: 1000, props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Dashboard' } }, state: '{ from: null }',
  main: `${strip}
${when('sDash', dashboard, true)}${when('sList', `${title('Employees')}${list(focusBar, '', ['Name', 'Position', 'Status'], [nameCell, '{{r.position}}', 'Active'], 'Nobody matches this filter any more')}`)}${when('sEmp', employee)}${when('sImport', imported)}
${dialogs}`,
  vals: `const MAP = ${JSON.stringify(MAP)};
      const start = this.props.state ?? 'Dashboard', TODAY = '2026-12-29', LAST = '2027-03-29';
      const visa = (x) => x === 'Work visa' || x === 'Student visa';
      const P = [['Mei Lin', 'Packer', 'Work visa', '2027-02-20', false], ['Tomas Silva', 'Forklift driver', 'Student visa', '2026-12-12', false], ['Aroha Ngata', 'Machine operator', '', '', true], ['Sione Tau', 'Packer', '', '', true], ['Ravi Patel', 'Team leader', 'Work visa', '2027-03-29', false]].map(([name, position, status, date, imported]) => ({ name, position, status, date, imported }));
      const SOLVED = P.map((p) => Object.assign({}, p, { status: 'New Zealand resident', date: '' }));
      const D = { scr: 'dash', task: 'soon', who: 0, access: 'full', dlg: false, load: 'ok', next: 'ok', status: '', date: '', err: '', busy: false, ask: false, clash: false, shown: false, people: P, log: [], views: [] };
      const first = MAP[start] || {};
      const cur = s.from !== start ? Object.assign({}, D, first, { people: first.people === 'solved' ? SOLVED : P }) : s;
      const set = (n) => this.setState(Object.assign({}, cur, { from: start, clash: false }, n));
      const nice = (iso) => { const p = iso.split('-'); return Number(p[2]) + ' ' + ['Jan','Feb','Mar','Apr','May','Jun','Jul','Aug','Sep','Oct','Nov','Dec'][Number(p[1]) - 1] + ' ' + p[0]; };
      const full = cur.access === 'full', p = cur.people[cur.who];
      const IN = { expired: (x) => visa(x.status) && x.date < TODAY, soon: (x) => visa(x.status) && x.date >= TODAY && x.date <= LAST, missing: (x) => !x.status };
      const NAME = { expired: 'Visa expired', soon: 'Visa expires within 90 days', missing: 'Right to work not recorded' };
      const who = (k) => cur.people.filter(IN[k]).sort((a, b) => a.date < b.date ? -1 : 1);
      const openPerson = (x) => (e) => { if (e && e.preventDefault) { e.preventDefault(); e.stopPropagation(); } set({ scr: 'emp', who: cur.people.indexOf(x), shown: false, dlg: false }); };
      const LOOK = { expired: ['#FECACA', '#FEF2F2', '#B91C1C'], soon: ['#FDE68A', '#FFFBEB', '#B45309'], missing: ['#FDE68A', '#FFFBEB', '#B45309'] };
      const task = (k) => { const l = who(k), more = l.length - 3; return { n: l.length, title: NAME[k], names: l.slice(0, 3).map((x) => x.name).join(', ') + (more > 0 ? ' and ' + more + ' more' : '') + (k === 'missing' ? ' · since 29 Dec 2026' : ''), tag: k === 'expired' ? 'Overdue' : '', line: LOOK[k][0], fill: LOOK[k][1], ink: LOOK[k][2], open: l.length === 1 ? openPerson(l[0]) : () => set({ scr: 'list', task: k }) }; };
      const open = (full ? ['expired', 'soon', 'missing'] : ['missing']).filter((k) => who(k).length).map(task);
      const rows = who(cur.task).map((x) => ({ name: x.name, position: x.position, ini: x.name.split(' ').map((w) => w[0]).join(''), open: openPerson(x) }));
      const now = 'hr.admin@example.co.nz · 29 Dec 2026, 14:15';
      const holdsDate = !!p.date, loading = cur.dlg && holdsDate && cur.load === 'loading', loadFailed = cur.dlg && holdsDate && cur.load === 'failed', ready = !loading && !loadFailed;
      const needsDate = visa(cur.status);
      const save = () => {
        if (!cur.status) return set({ err: 'status' });
        if (needsDate && !cur.date) return set({ err: 'none' });
        if (needsDate && (cur.date < '2016-12-29' || cur.date > '2036-12-29')) return set({ err: 'far' });
        if (cur.next === 'clash') return set({ dlg: false, err: '', next: 'ok', clash: true });
        if (cur.next === 'refused') return set({ err: 'refused', next: 'ok' });
        if (cur.next === 'fail') return set({ err: 'server', next: 'ok' });
        const date = needsDate ? cur.date : '', changed = [cur.status !== p.status && 'Status', date !== p.date && 'Visa expiry date'].filter(Boolean);
        set({ dlg: false, err: '', busy: false, shown: false, people: cur.people.map((x) => x === p ? Object.assign({}, x, { status: cur.status, date }) : x), log: changed.length ? [{ title: 'Right to work updated', meta: 'Changed: ' + changed.join(', ') + ' · ' + now }].concat(cur.log) : cur.log });
      };
      const opts = (items, on, fn) => items.map(([label, k]) => ({ label, on: on === k, line: on === k ? '#4338CA' : '#D4D1CA', fill: on === k ? '#EEF2FF' : '#FFFFFF', ink: on === k ? '#4338CA' : '#4A5361', pick: () => fn(k) }));
      const field = (k) => (e) => set({ [k]: e.target.value, err: '' });
      const logged = (what) => ['hr.admin@example.co.nz · ' + what + ' · 29 Dec 2026, 14:15'].concat(cur.views);
      return { sDash: cur.scr === 'dash', sList: cur.scr === 'list', sEmp: cur.scr === 'emp', sImport: cur.scr === 'import', tasks: open, noTasks: open.length === 0,
        focus: NAME[cur.task], total: rows.length, rows, some: rows.length > 0, none: rows.length === 0, focused: true, clear: () => set({ scr: 'dash' }), toMissing: (e) => { e.preventDefault(); set({ scr: 'list', task: 'missing' }); },
        person: p.name, hasStatus: !!p.status, hasStatusNo: !p.status, statusLabel: p.status, visaVisible: full && visa(p.status), visaWithheld: !full && visa(p.status), shownExpiry: p.date ? (cur.shown ? nice(p.date) : '•• ••• ' + p.date.slice(0, 4)) : '', isExpired: IN.expired(p), isSoon: IN.soon(p),
        canShow: full && holdsDate, showLabel: cur.shown ? 'Hide' : 'Show', show: () => set({ shown: !cur.shown, views: cur.shown ? cur.views : logged('Right to work details') }), mayEdit: full, viewed: cur.views.length > 0, viewedNo: cur.views.length === 0, views: cur.views,
        openDialog: () => set({ dlg: true, status: p.status, date: p.date, err: '', busy: false, views: holdsDate && cur.load === 'ok' ? logged('Right to work details · Edit right to work') : cur.views }),
        dEdit: cur.dlg, loading, loadFailed, ready, notReady: !ready, retry: () => set({ load: 'ok', status: p.status, date: p.date }), close: () => ready && (cur.status !== p.status || cur.date !== p.date) ? set({ ask: true }) : set({ dlg: false, err: '' }), asking: cur.ask, keep: () => set({ ask: false }), discard: () => set({ ask: false, dlg: false, err: '' }), refused: cur.err === 'refused', clash: cur.clash, limited: !full, noPayroll: full && p.imported, hasPayroll: full && !p.imported, save, status: cur.status, date: cur.date, on: { status: field('status'), date: field('date') }, needsDate,
        eStatus: cur.err === 'status', eDate: cur.err === 'none' || cur.err === 'far', eDateNo: !(cur.err === 'none' || cur.err === 'far'), eDateText: cur.err === 'far' ? 'Check the year: the date must be within 10 years of today.' : 'Visa expiry date is required.', isPast: needsDate && !!cur.date && cur.date < TODAY && !cur.err, serverError: cur.err === 'server', idle: !cur.busy, busy: cur.busy,
        events: cur.log.concat([{ title: p.imported ? 'Imported from a spreadsheet' : 'Activated as an employee', meta: now }]),
        screens: opts([['Dashboard', 'dash'], ['After an import', 'import']], cur.scr, (k) => set({ scr: k, dlg: false })), access: opts([['Owner or admin', 'full'], ['No personal details', 'limited']], cur.access, (k) => set({ access: k, dlg: false })),
        loads: opts([['Works', 'ok'], ['Is slow', 'loading'], ['Fails', 'failed']], cur.load, (k) => set({ load: k })), nexts: opts([['Works', 'ok'], ['Fails', 'fail'], ['Finds a change', 'clash'], ['Is not allowed', 'refused']], cur.next, (k) => set({ next: k }))
      };`,
})
