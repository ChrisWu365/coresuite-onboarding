// Slice 54: import employees from a spreadsheet. One interactive board: the State tweak starts from a situation; choosing a
// file, the filters, the import and every way out of it work.
import { T, page, pageHead, empty } from './build.mjs'
import { when, click } from './members-parts.mjs'
import { shell, list, nameCell, muted } from './navigation-parts.mjs'
import { chooseStep, previewStep, doneStep, importPage, refused, person, dashboard, filterLine, discard, strip } from './import-parts.mjs'

const MAP = {
  'Choose a file': { scr: 'import' }, 'File cannot be read': { scr: 'import', step: 'bad' }, 'Checking the file': { scr: 'import', step: 'checking' },
  'Preview: rows to fix': { scr: 'import', step: 'preview', data: 'errors', tab: 'fix' }, 'Preview: ready': { scr: 'import', step: 'preview', data: 'ready' },
  'Preview: nobody to import': { scr: 'import', step: 'preview', data: 'known' }, 'Preview: result has changed': { scr: 'import', step: 'preview', data: 'moved', changed: true },
  Importing: { scr: 'import', step: 'preview', data: 'ready', busy: true }, 'Import not confirmed': { scr: 'import', step: 'preview', data: 'ready', lost: true },
  Imported: { scr: 'import', step: 'done', data: 'ready', saved: true }, 'Discard?': { scr: 'import', step: 'preview', data: 'ready', ask: 'emp' },
  'Leave while importing?': { scr: 'import', step: 'preview', data: 'ready', busy: true, ask: 'emp' }, 'Employee list': { scr: 'emp' }, 'Employee list: nobody yet': { scr: 'emp', bare: true }, 'Employee list: read only': { scr: 'emp', access: 'read' }, 'Page without access': { scr: 'import', access: 'read' }, 'Import is busy': { scr: 'import', step: 'preview', data: 'ready', full: true }, 'Dashboard after the import': { scr: 'dash', saved: true }, 'Imported employee': { scr: 'person', saved: true },
}
const listHead = pageHead({ title: 'Employees', meta: `<span style="font-size: 15px; color: ${T.muted}">{{total}}</span>`, actions: when('may', click('secondary', 'Import employees', 'openImport'), true) })
page({
  file: 'Import.dc.html', title: 'Import employees', h: 1100, props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Choose a file' } }, state: '{ from: null }',
  bare: shell(`${strip}
${when('sEmp', `${listHead}${when('nobody', `<section style="background: #FFFFFF; border: 1px solid ${T.border}; border-radius: ${T.r.card}">${empty('No employees yet', 'Employees appear here when you activate a worker, or when you import the people who already work for you.', when('may', click('secondary', 'Import employees', 'openImport', { size: 'sm' }), true))}</section>`)}${when('people', filterLine + list('', '', ['Name', 'Position', 'Status', 'Site'], [nameCell, '{{r.position}}', 'Active', '{{r.site}}'], ''), true)}`)}
${importPage(chooseStep + previewStep + doneStep)}${refused}${person}${dashboard}
${when('sOther', `${pageHead({ title: '{{otherTitle}}' })}${muted('This page does not change in this slice.')}`)}
${discard}`),
  vals: `const MAP = ${JSON.stringify(MAP)};
      const start = this.props.state ?? 'Choose a file';
      const D = { scr: 'import', step: 'choose', data: 'errors', tab: 'all', changed: false, lost: false, full: false, filter: false, busy: false, saved: false, ask: null, access: 'full', next: 'errors', works: 'ok', bare: false };
      const cur = s.from !== start ? Object.assign({}, D, MAP[start]) : s;
      const set = (n) => this.setState(Object.assign({}, cur, { from: start }, n));
      const E = (column, text) => ({ column, text, kind: '', ink: '${T.bad[0]}' }), W = (column, text) => ({ column, text, kind: 'Check: ', ink: '${T.warn[0]}' });
      const row = (n, name, email, position, start, site, o, problems) => ({ n, name, email, position, start, site: site || 'None', siteNew: o === 'in' && site === 'Wiri Cold Store', o, problems: problems || [] });
      const base = [row(2, 'Aroha Ngata', 'aroha@example.co.nz', 'Machine operator', '4 Mar 2019', 'Penrose Depot', 'in'), row(3, 'Sione Tau', 'sione.tau@example.co.nz', 'Forklift driver', '12 Aug 2024', 'Wiri Cold Store', 'in', [W('Phone', 'a leading 0 may be missing, because Excel stored it as a number.')])];
      const tail = [row(7, 'Grace Holm', 'grace.holm@example.co.nz', 'Team leader', '1 Feb 2016', 'Penrose Depot', 'known'), row(8, 'Peter Marsh', 'p.marsh@example.co.nz', 'Packer', '9 Jun 2021', '', 'left')];
      const good = [row(4, 'Mei Lin', 'mei.lin@example.co.nz', 'Packer', '9 Mar 2026', 'Wiri Cold Store', 'in'), row(5, 'Tom Baker', 'tom@example.co.nz', 'Packer', '2 Nov 2025', '', 'in'), row(6, 'Ana Petelo', 'ana.petelo@example.co.nz', 'Quality checker', '15 Jan 2023', 'Penrose Depot', 'in', [W('Full name', 'an employee with this name already exists with another email. Is it the same person?')])];
      const bad = [row(4, 'Mei Lin', 'mei.lin@example', 'Packer', '', 'Old Yard', 'fix', [E('Email', 'enter a valid email address.'), E('Start date', 'this is not a date. Write it like 9/3/2026.'), E('Site', 'Old Yard is deactivated. Reactivate it or choose another site.')]), row(5, 'Tom Baker', 'tom@example.co.nz', 'Packer', '12 Jan 2027', '', 'fix', [E('Start date', 'this person has not started yet. Invite them as a candidate.')]), row(6, 'Ana Petelo', 'ana.petelo@example.co.nz', 'Quality checker', '15 Jan 2023', 'Penrose Depot', 'fix', [E('Email', 'this person is being onboarded as a candidate. Activate or close the candidate, or remove this row.')])];
      const asKnown = (r) => Object.assign({}, r, { o: 'known', siteNew: false, problems: [] });
      const DATA = { errors: base.concat(bad, tail), ready: base.concat(good, tail), moved: [base[0], base[1], asKnown(good[0]), good[1], good[2]].concat(tail), known: base.concat(good).map(asKnown).concat(tail) };
      const LOOK = { in: ['Import', ${JSON.stringify(T.ok)}], fix: ['Fix', ${JSON.stringify(T.bad)}], known: ['Already in CoreSuite', ${JSON.stringify(T.neutral)}], left: ['Former employee', ${JSON.stringify(T.neutral)}] };
      const all = DATA[cur.data], num = (o) => all.filter((r) => r.o === o).length, toImport = num('in'), toFix = num('fix'), skipped = num('known') + num('left');
      const group = { all: () => true, in: (r) => r.o === 'in', fix: (r) => r.o === 'fix', skip: (r) => r.o === 'known' || r.o === 'left' };
      const may = cur.access === 'full', onImport = cur.scr === 'import' && may, step = cur.step;
      const preview = onImport && step === 'preview', holds = onImport && ['checking', 'preview'].includes(step);
      const people = (n) => n + (n === 1 ? ' person' : ' people');
      const leave = (scr) => holds ? set({ ask: scr }) : set({ scr, step: 'choose', changed: false, lost: false, full: false, filter: false, busy: false });
      const go = (scr) => (e) => { if (e && e.preventDefault) { e.preventDefault(); e.stopPropagation(); } leave(scr); };
      const show = (data, n) => set(Object.assign({ step: 'preview', data, tab: data === 'errors' ? 'fix' : 'all', changed: false, lost: false, full: false, busy: false }, n));
      const newNames = all.filter((r) => r.siteNew).length;
      const bg = {}, to = {}; ['dash', 'cand', 'emp', 'sites', 'tpl', 'hs', 'log'].forEach((k) => { bg[k] = k === 'emp' && ['emp', 'import', 'person'].includes(cur.scr) || k === cur.scr ? '#FFFFFF' : 'transparent'; to[k] = go(k); });
      const opts = (items, on, fn) => items.map(([label, k]) => ({ label, on: on === k, line: on === k ? '${T.accent}' : '${T.borderStrong}', fill: on === k ? '${T.accentSoft}' : '#FFFFFF', ink: on === k ? '${T.accent}' : '${T.text2}', pick: () => fn(k) }));
      const at = step === 'done' ? 2 : step === 'preview' ? 1 : 0;
      const listed = (cur.filter ? [] : [['Grace Holm', 'Team leader', 'Penrose Depot']]).concat(cur.saved ? DATA.ready.filter((r) => r.o === 'in').map((r) => [r.name, r.position, r.site]) : []);
      const shown = cur.scr === 'emp' ? listed.map(([name, position, site]) => ({ name, position, site, ini: name.split(' ').map((p) => p[0]).join(''), open: go('person') })) : all.filter(group[cur.tab]).map((r) => { const look = LOOK[r.o]; return Object.assign({}, r, { outcome: look[0], ink: look[1][0], fill: look[1][1], line: look[1][2], known: r.o === 'known' || r.o === 'left', problems: r.o === 'left' ? [{ column: 'Left on 3 Apr 2025', kind: '', text: 'invite them as a candidate if they come back.', ink: '${T.text2}' }] : r.problems }); });
      return { sEmp: cur.scr === 'emp', sImport: onImport, sRefused: cur.scr === 'import' && !may, sPerson: cur.scr === 'person', sDash: cur.scr === 'dash', noHs: cur.saved, noTask: !cur.saved, openNoHs: (e) => { e.preventDefault(); set({ scr: 'emp', filter: true }); }, filtered: cur.filter, clearFilter: () => set({ filter: false }), full: cur.full, sOther: ['cand', 'sites', 'tpl', 'hs', 'log'].includes(cur.scr), otherTitle: { cand: 'Candidates', sites: 'Sites', tpl: 'Contract templates', hs: 'H&S documents', log: 'Email log' }[cur.scr] || '',
        go: to, bg, needs: 3, may, nobody: cur.bare && !cur.saved, people: !(cur.bare && !cur.saved), total: cur.bare && !cur.saved ? 0 : listed.length, openImport: go('import'), openList: go('emp'), openPerson: go('person'), cancel: go('emp'),
        steps: ['Choose a file', 'Check', 'Done'].map((label, i) => ({ label, n: i + 1, current: i === at ? 'step' : 'false', weight: i === at ? 600 : 500, ink: i === at ? '${T.text}' : '${T.muted}', line: i <= at ? '${T.accent}' : '${T.borderStrong}', fill: i <= at ? '${T.accent}' : '#FFFFFF', num: i <= at ? '#FFFFFF' : '${T.muted}' })),
        sChoose: onImport && ['choose', 'bad', 'checking'].includes(step), noFile: step === 'choose', fileBad: step === 'bad', checking: onImport && step === 'checking', file: step === 'bad' ? 'staff-list.xls' : 'our-people.xlsx', size: '24 KB', fileError: 'This is not an .xlsx file, or it is protected with a password. In Excel choose Save as, Excel Workbook (.xlsx), without a password.',
        choose: (e) => { if (e && e.preventDefault) e.preventDefault(); set({ step: 'checking', changed: false, lost: false }); }, removeFile: () => set({ step: 'choose', changed: false, lost: false }), finishCheck: () => cur.next === 'bad' ? set({ step: 'bad' }) : show(cur.saved && cur.next === 'ready' ? 'known' : cur.next), recheck: () => show('known'),
        sPreview: preview, hasErrors: preview && toFix > 0, errorTitle: toFix + (toFix === 1 ? ' row needs' : ' rows need') + ' fixing before you can import', allKnown: preview && !toFix && !toImport, changed: cur.changed, lost: cur.lost,
        sumText: people(toImport) + (skipped ? '; ' + skipped + ' skipped' : '') + (toFix ? '; ' + toFix + ' to fix' : ''), hasNew: newNames > 0, newSites: 'Wiri Cold Store (' + people(newNames) + ')', alsoText: 'Phone (' + toImport + '), Date of birth (' + Math.max(0, toImport - 1) + '), Address (' + toImport + '), Emergency contact (' + Math.max(0, toImport - 1) + ')',
        tabs: [['All', 'all', all.length], ['To import', 'in', toImport], ['To fix', 'fix', toFix], ['Skipped', 'skip', skipped]].map(([label, k, n]) => ({ label, n, on: cur.tab === k, line: cur.tab === k ? '${T.accent}' : 'transparent', ink: cur.tab === k ? '${T.text}' : '${T.text2}', tone: k === 'fix' && n ? '${T.bad[0]}' : '${T.muted}', pick: () => set({ tab: k }) })),
        rows: shown, some: shown.length > 0, none: shown.length === 0, focused: false,
        canImport: preview && !toFix && toImport > 0 && !cur.lost, importLabel: 'Import ' + people(toImport), idle: !cur.busy, importing: preview && cur.busy, runImport: () => set({ busy: true, changed: false, full: false }),
        finishImport: () => cur.works === 'moved' ? show('moved', { changed: true, works: 'ok' }) : cur.works === 'lost' ? set({ busy: false, lost: true, saved: true }) : cur.works === 'full' ? set({ busy: false, full: true, works: 'ok' }) : set({ busy: false, step: 'done', saved: true }),
        sDone: onImport && step === 'done', doneTitle: people(toImport) + ' imported', doneText: skipped + ' skipped, because they are already in CoreSuite or have left. ' + (newNames ? 'New site: Wiri Cold Store.' : 'No new site.'),
        asking: !!cur.ask, keep: () => set({ ask: null }), askTitle: cur.busy ? 'The import is still running' : 'Discard changes?', askText: cur.busy ? 'Either everyone is imported or nobody. If you leave now, you do not see the result here: look in the employee list.' : 'What you entered has not been saved.', askKeep: cur.busy ? 'Stay on this page' : 'Keep editing', askLeave: cur.busy ? 'Leave' : 'Discard changes', discard: () => set({ scr: cur.ask, saved: cur.saved || cur.busy, busy: false, ask: null, step: 'choose', changed: false, lost: false }),
        accessOpts: opts([['Owner or admin', 'full'], ['Read only', 'read']], cur.access, (k) => set({ access: k })), fileOpts: opts([['Has errors', 'errors'], ['Is correct', 'ready'], ['Everyone is known', 'known'], ['Cannot be read', 'bad']], cur.next, (k) => set({ next: k })), importOpts: opts([['Works', 'ok'], ['Finds a change', 'moved'], ['Loses the connection', 'lost'], ['Server is busy', 'full']], cur.works, (k) => set({ works: k }))
      };`,
})
