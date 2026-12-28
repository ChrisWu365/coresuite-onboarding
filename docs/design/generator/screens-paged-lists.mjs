// Slice 52: employees and candidates in pages. Search, order, tabs, site filter and pages answer together. One interactive
// board: the State tweak starts from a situation; the strip shows the address and lets the next load be slow or fail.
import { T, badge, btn, page } from './build.mjs'
import { when, click } from './members-parts.mjs'
import { off } from './platform-parts.mjs'
import { shell, title, tabs, focusBar, search, muted } from './navigation-parts.mjs'

const pick = (label, items) => `<span style="display: flex; flex-wrap: wrap; align-items: center; gap: 4px"><span style="margin-right: 4px">${label}</span><sc-for list="{{${items}}}" as="o" hint-placeholder-count="2"><button type="button" aria-pressed="{{o.on}}" onClick="{{o.pick}}" style="height: 28px; padding: 0 10px; border: 1px solid {{o.line}}; border-radius: 999px; background: {{o.fill}}; color: {{o.ink}}; font: inherit; font-size: 12px; font-weight: 500; cursor: pointer">{{o.label}}</button></sc-for></span>`
const strip = `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 20px; padding: 8px 12px; border: 1px dashed ${T.borderStrong}; border-radius: ${T.r.card}; font-size: 12px; color: ${T.muted}"><span style="font-weight: 600">Prototype only</span><span style="overflow-wrap: anywhere">Address: <strong style="color: ${T.text}">{{url}}</strong></span>${pick('Next load', 'nexts')}${when('loading', click('secondary', 'Finish loading', 'finish', { size: 'sm' }))}</div>`
const select = (label, hole, options) => `<select aria-label="${label}" value="{{${hole}}}" onChange="{{on.${hole}}}" style="height: 36px; padding: 0 8px; border: 1px solid ${T.borderStrong}; border-radius: ${T.r.control}; background: ${T.surface}; font: inherit; color: ${T.text}">${options.map(([v, l]) => `<option value="${v}">${l}</option>`).join('')}</select>`
const box = (hole, heading, hint, action = '') => when(hole, `<div style="padding: 40px 24px; text-align: center; display: flex; flex-direction: column; align-items: center; gap: 10px"><span style="font-weight: 600">${heading}</span>${hint ? muted(hint) : ''}${action}</div>`)
const pager = `<div style="display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 12px; padding: 12px 20px; border-top: 1px solid ${T.border}; font-size: 13px; color: ${T.text2}"><span style="font-variant-numeric: tabular-nums">Showing {{from}}–{{to}} of {{total}}</span>${when('many', `<div style="display: flex; gap: 8px">${when('hasPrev', click('secondary', 'Previous', 'prev', { size: 'sm' }))}${when('noPrev', off(btn('secondary', 'Previous', { size: 'sm' })), true)}${when('hasNext', click('secondary', 'Next', 'next', { size: 'sm' }), true)}${when('noNext', off(btn('secondary', 'Next', { size: 'sm' })))}</div>`, true)}</div>`
const list = (cols, cells, right) => `<section style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; overflow: hidden"><div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; padding: 0 16px 0 12px; border-bottom: 1px solid ${T.border}">${when('focused', focusBar)}${when('open', tabs, true)}<div style="margin-left: auto; display: flex; flex-wrap: wrap; align-items: center; gap: 8px; padding: 6px 0">${right}</div></div>
${when('some', `<div aria-busy="{{loading}}" style="opacity: {{fade}}"><div style="overflow-x: auto"><table class="t" style="width: 100%; min-width: 640px; text-align: left"><thead><tr>${cols.map((c) => `<th scope="col" style="padding: 8px 20px; font-size: 12px; font-weight: 500; color: ${T.muted}; background: ${T.subtle}">${c}</th>`).join('')}</tr></thead><tbody><sc-for list="{{rows}}" as="r" hint-placeholder-count="6"><tr>${cells.map((c, i) => `<td style="padding: 10px 20px; border-bottom: 1px solid #F1F0EC; color: ${i ? T.text2 : T.text}; font-weight: ${i ? 400 : 500}">${c}</td>`).join('')}</tr></sc-for></tbody></table></div>${pager}</div>`, true)}
${box('noMatch', 'No {{noun}} match your search.', 'To find someone by email, enter the whole address.')}
${box('pastEnd', 'This page is empty.', 'The list has {{total}} {{noun}}.', click('secondary', 'Back to the first page', 'first', { size: 'sm' }))}
${box('gone', 'Nobody is on this list any more.', '', click('secondary', 'Remove filter', 'clear', { size: 'sm' }))}
${box('emptyCompany', 'No {{noun}} yet', '{{emptyHint}}')}
${when('failed', `<div role="alert" style="padding: 24px; display: flex; align-items: center; gap: 12px; color: ${T.bad[0]}">Could not load the {{noun}}. Reload the page to try again.${click('secondary', 'Retry', 'retry', { size: 'sm' })}</div>`)}</section>`

const MAP = {
  'Employees: first page': {}, 'Employees: last page': { p: 5 }, 'Employees: by name': { sort: 'Name' }, 'Employees: one page, no pager': { q: 'cleaner', site: 'none' }, 'Employees: whole email address': { q: 'person7@example.co.nz' },
  'Employees: part of an email address': { q: 'person7@' }, 'Employees: opened from a task': { focus: 'Work visa expired' }, 'Employees: task with nobody left': { focus: 'Work visa expired', solved: true }, 'Employees: page past the end': { p: 9 },
  'Employees: next page loading': { loading: true }, 'Employees: failed': { failed: true }, 'Employees: empty company': { none: true }, 'Candidates: first page': { scr: 'cand' }, 'Candidates: finished, page 2': { scr: 'cand', tab: 'Finished', p: 2 }, 'Candidates: search without result': { scr: 'cand', q: 'xyz' },
}
const right = (what, sorts) => search('Search ' + what).replace(`placeholder="Search ${what}"`, 'maxlength="254" placeholder="Search name, position or full email"').replace('width: 250px', 'width: 290px') + when('isEmp', when('open', select('Filter by site', 'site', [['', 'All sites'], ['none', 'Not assigned']]), true), true) + select('Order', 'sort', sorts)
page({
  file: 'PagedLists.dc.html', title: 'Paged lists', h: 1000, props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Employees: first page' } }, state: '{ from: null }',
  bare: shell(`${strip}
${when('isEmp', title('Employees') + list(['Name', 'Position', 'Sites', 'Status', 'Start date'], ['{{r.name}}', '{{r.job}}', '{{r.site}}', badge('neutral', '{{r.status}}'), '{{r.date}}'], right('employees', [['', 'Newest first'], ['Name', 'Name'], ['StartDate', 'Start date, latest first']])), true)}
${when('isCand', title('Candidates') + list(['Name', 'Job role', 'Status', 'Created'], ['{{r.name}}', '{{r.job}}', badge('neutral', '{{r.status}}'), '{{r.date}}'], right('candidates', [['', 'Newest first'], ['Oldest', 'Oldest first'], ['Name', 'Name']])))}`),
  vals: `const MAP = ${JSON.stringify(MAP)}, SIZE = 50, start = this.props.state ?? 'Employees: first page';
      const D = { scr: 'emp', tab: '', focus: '', q: '', site: '', sort: '', p: 1, next: 'ok', loading: false, failed: false, solved: false, none: false, shown: null };
      const cur = s.from !== start ? Object.assign({}, D, MAP[start]) : s;
      const FIRST = ['Aroha', 'Ben', 'Chloe', 'Daniel', 'Ella', 'Finn', 'Hēmi', 'Isla', 'Jack', 'Kiri', 'Liam', 'Mere', 'Noah'], LAST = ['Baker', 'Chen', 'Hart', 'Kaur', 'Moana', 'Ngata', 'Patel', 'Reid', 'Singh', 'Tipene', 'Williams'], JOBS = ['Picker packer', 'Labourer', 'Cleaner', 'Forklift operator', 'Driver'];
      const emp = cur.scr === 'emp', noun = emp ? 'employees' : 'candidates';
      const day = (i) => new Date(Date.UTC(2026, 11, 28) - i * 86400000 * 2).toLocaleDateString('en-NZ', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' });
      const STATUS = emp ? ['Active', 'Active', 'Active', 'Onboarding', 'Active', 'Offboarding', 'Active', 'Active', 'Inactive'] : ['Invited', 'Pending review', 'Active', 'Closed', 'Active', 'Contract ready', 'Active', 'Closed', 'Active'];
      const all = cur.none ? [] : Array.from({ length: emp ? 236 : 310 }, (_, i) => ({ i, name: FIRST[i % 13] + ' ' + LAST[(i * 7) % 11], job: JOBS[i % 5], email: 'person' + i + '@example.co.nz', status: STATUS[i % 9], site: i % 6 === 0 ? 'Not assigned' : i % 2 ? 'Penrose Depot' : 'Wiri Cold Store', date: day(i), visa: i % 60 === 7 }));
      const fin = (r) => r.status === 'Active' || r.status === 'Closed', you = (r) => r.status === 'Pending review';
      const TAB = emp ? { Current: (r) => r.status !== 'Inactive', Active: (r) => r.status === 'Active', Onboarding: (r) => r.status === 'Onboarding', Offboarding: (r) => r.status === 'Offboarding', Inactive: (r) => r.status === 'Inactive' } : { 'In progress': (r) => !fin(r), 'Needs you': you, 'Waiting on candidate': (r) => !fin(r) && !you(r), Finished: fin };
      const names = Object.keys(TAB), tab = cur.tab || names[0], q = cur.q.trim().toLowerCase();
      const base = all.filter((r) => (!q || r.name.toLowerCase().includes(q) || r.job.toLowerCase().includes(q) || r.email === q) && (cur.focus || cur.site !== 'none' || r.site === 'Not assigned'));
      const hit = base.filter(cur.focus ? (r) => r.visa && !cur.solved : TAB[tab]);
      if (cur.sort === 'Name') hit.sort((a, b) => a.name.localeCompare(b.name, 'mi')); else if (cur.sort === 'Oldest') hit.reverse();
      const at = (cur.p - 1) * SIZE, rows = hit.slice(at, at + SIZE), total = hit.length, ok = !cur.failed;
      const set = (n) => this.setState(Object.assign({}, cur, { from: start }, n));
      // Every change of what is listed is one load: it may be slow or fail, as chosen in the strip.
      const load = (n) => set(Object.assign({ p: 1, loading: cur.next === 'slow', failed: cur.next === 'fail', next: 'ok' }, n));
      const url = '/app/' + noun + ([cur.focus && 'task=visa-expired', cur.tab && (emp ? 'status=' : 'tab=') + cur.tab.toLowerCase(), cur.site && 'site=' + cur.site, cur.sort && 'sort=' + cur.sort, cur.p > 1 && 'page=' + cur.p].filter(Boolean).join('&')).replace(/^(?=.)/, '?');
      return { isEmp: emp, isCand: !emp, noun, rows, url, total: cur.loading ? '' : total, from: at + 1, to: Math.min(at + SIZE, total), fade: cur.loading ? 0.5 : 1, loading: cur.loading, failed: cur.failed,
        some: ok && rows.length > 0, many: total > SIZE, hasPrev: !cur.loading && cur.p > 1, noPrev: cur.loading || cur.p <= 1, hasNext: !cur.loading && at + SIZE < total, noNext: cur.loading || at + SIZE >= total,
        noMatch: ok && !cur.none && total === 0 && !!q, gone: ok && total === 0 && !q && !!cur.focus, pastEnd: ok && total > 0 && rows.length === 0, emptyCompany: ok && cur.none && !q, emptyHint: emp ? 'Employees appear here when you activate a worker.' : 'Add the first one to get started.',
        focused: !!cur.focus, open: !cur.focus, focus: cur.focus, clear: () => load({ focus: '' }), first: () => load({}), prev: () => load({ p: cur.p - 1 }), next: () => load({ p: cur.p + 1 }), retry: () => load({ p: cur.p }), finish: () => set({ loading: false }),
        q: cur.q, site: cur.site, sort: cur.sort, on: { q: (e) => load({ q: e.target.value }), site: (e) => load({ site: e.target.value }), sort: (e) => load({ sort: e.target.value }) },
        tabs: names.map((k) => ({ label: k, n: cur.loading ? '' : base.filter(TAB[k]).length, on: k === tab, line: k === tab ? '${T.accent}' : 'transparent', ink: k === tab ? '${T.text}' : '${T.text2}', tone: k === 'Needs you' ? '${T.warn[0]}' : '${T.muted}', pick: () => load({ tab: k === names[0] ? '' : k }) })),
        go: { dash: () => {}, cand: () => load({ scr: 'cand', tab: '', focus: '', q: '', site: '', sort: '' }), emp: () => load({ scr: 'emp', tab: '', focus: '', q: '', site: '', sort: '' }), sites: () => {}, tpl: () => {}, hs: () => {}, log: () => {} }, bg: { emp: emp ? '#FFFFFF' : 'transparent', cand: emp ? 'transparent' : '#FFFFFF' }, needs: 12,
        nexts: [['Works', 'ok'], ['Slow', 'slow'], ['Fails', 'fail']].map(([label, v]) => ({ label, on: cur.next === v, line: cur.next === v ? '${T.accent}' : '${T.borderStrong}', fill: cur.next === v ? '${T.accentSoft}' : '#FFFFFF', ink: cur.next === v ? '${T.accent}' : '${T.text2}', pick: () => set({ next: v }) }))
      };`,
})
