import { T, I, icon, badge, chip, btn, h2, card, field, row, table, alert, empty, avatar, link, dim, pageHead, page, esc } from './build.mjs'
import { fileField } from './build.mjs'

// ---------- shared mock data: one small labour-hire workforce ----------
const people = [
  ['Aroha Ngata', 'Site supervisor', ['Auckland CBD', 'Penrose'], 'Active', '3 Mar 2025'],
  ['Liam Chen', 'Forklift operator', ['Penrose'], 'Active', '12 May 2025'],
  ['Priya Sharma', 'Warehouse assistant', ['East Tamaki'], 'Onboarding', '15 Dec 2026'],
  ['Tom Williams', 'Cleaner', ['Auckland CBD'], 'Active', '7 Jul 2025'],
  ['Mere Tipene', 'Team leader', ['Penrose', 'East Tamaki'], 'Offboarding', '20 Jan 2025'],
  ['Sofia Rossi', 'Admin assistant', ['Head office'], 'Active', '1 Sep 2025'],
  ['Daniel Kim', 'Driver', [], 'Onboarding', '16 Dec 2026'],
  ['Ana Lemalu', 'Labourer', [], 'Onboarding', '16 Dec 2026'],
  ['Ben Taylor', 'Labourer', ['East Tamaki'], 'Active', '2 Feb 2026'],
  ['Ruby Martin', 'Picker packer', ['Penrose'], 'Active', '9 Mar 2026'],
  ['Sam Patel', 'Forklift operator', ['Penrose'], 'Active', '14 Apr 2025'],
  ['Hemi Walker', 'Labourer', ['Auckland CBD'], 'Active', '30 Jun 2025'],
  ['Grace Liu', 'Cleaner', ['Auckland CBD'], 'Active', '11 Aug 2025'],
  ['Noah Smith', 'Labourer', ['East Tamaki'], 'Active', '5 Oct 2025'],
  ['Isla Brown', 'Picker packer', ['Penrose'], 'Active', '19 Jan 2026'],
  ['Wiremu Paki', 'Site supervisor', ['East Tamaki'], 'Active', '23 Feb 2025'],
  ['Chloe Wilson', 'Cleaner', ['Auckland CBD'], 'Active', '4 May 2026'],
  ['Ethan Jones', 'Driver', ['Head office'], 'Active', '17 Jul 2026'],
  ['Mia Thompson', 'Picker packer', ['Auckland CBD'], 'Active', '8 Sep 2026'],
  ['Lucas Nguyen', 'Labourer', [], 'Active', '27 Oct 2026'],
]
const statusKind = { Active: 'ok', Onboarding: 'warn', Offboarding: 'warn', Inactive: 'neutral' }
const initials = (n) => n.split(' ').map((p) => p[0]).join('')
const count = (st) => people.filter((p) => p[3] === st).length
const unassigned = people.filter((p) => p[2].length === 0).length
const siteCounts = Object.entries(people.reduce((m, p) => { p[2].forEach((s) => { m[s] = (m[s] || 0) + 1 }); return m }, {})).sort((a, b) => b[1] - a[1])

// ---------- Dashboard ----------
const stat = (label, value, sub, href = 'Main.dc.html') => `<a href="${href}" class="task" style="display: flex; flex-direction: column; gap: 4px; padding: 16px 20px; text-decoration: none; border-right: 1px solid #F1F0EC">
<span style="font-size: 13px; font-weight: 500; color: ${T.text2}">${label}</span>
<span style="font-size: 28px; line-height: 32px; font-weight: 600; letter-spacing: -0.02em; font-variant-numeric: tabular-nums; color: ${T.text}">${value}</span>
<span style="font-size: 13px; color: ${T.muted}">${sub}</span></a>`
const task = (kind, n, title, detail, tag = '', href = '#') => {
  const [fg, bg, bd] = T[kind]
  return `<a href="${href}" class="task" style="display: flex; align-items: center; gap: 12px; padding: 12px 20px; border-top: 1px solid #F1F0EC; text-decoration: none">
<span style="width: 32px; height: 32px; flex: none; border-radius: 8px; border: 1px solid ${bd}; background: ${bg}; color: ${fg}; display: flex; align-items: center; justify-content: center; font-size: 14px; font-weight: 700; font-variant-numeric: tabular-nums">${n}</span>
<span style="flex: 1; min-width: 0; display: flex; flex-direction: column"><span style="font-weight: 600; color: ${T.text}">${esc(title)}</span><span style="font-size: 13px; color: ${T.muted}; white-space: nowrap; overflow: hidden; text-overflow: ellipsis">${esc(detail)}</span></span>
${tag}<span style="color: ${T.muted}; display: flex">${icon(I.chevron)}</span></a>`
}
const maxSite = siteCounts[0][1]
const dashboard = `${pageHead({ title: 'Dashboard' })}
${card({ title: 'Workforce', aside: link('All employees', 'Main.dc.html'), pad: false, body: `<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr))">
${stat('Active', count('Active'), `Across ${siteCounts.length} sites`)}
${stat('Onboarding', count('Onboarding'), 'Start 15–16 Dec')}
${stat('Offboarding', count('Offboarding'), 'Mere Tipene · last day 19 Dec')}
${stat('Not assigned to a site', unassigned, `<span style="color: ${T.warn[0]}; font-weight: 500">Needs a site</span>`)}
</div>` })}
<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(380px, 1fr)); gap: 20px; align-items: start">
${card({ title: 'Onboarding', aside: badge('warn', '6 open', false), pad: false, body: `<div style="margin-top: -1px">
${task('bad', 1, 'Onboarding link expired', 'Tama Rewi · expired 2 days ago', badge('bad', 'Overdue', false), 'CandidateDetail.dc.html')}
${task('warn', 3, 'Candidates to review', 'Jack O’Brien, Ella Hart, Kiri Moana · oldest 4 days', '', 'Candidates.dc.html')}
${task('info', 2, 'Ready to activate', 'Zoe Clarke, Leo Fraser', '', 'Candidates.dc.html')}
</div>` })}
${card({ title: 'Contracts & compliance', aside: badge('warn', '8 open', false), pad: false, body: `<div style="margin-top: -1px">
${task('bad', 1, 'Work visa expired', 'Sam Patel · expired 2 Dec 2026', badge('bad', 'Overdue', false), 'EmployeeDetail.dc.html')}
${task('bad', 1, 'Email failed to send', 'Contract to daniel.kim@example.co.nz', '', 'EmailOutbox.dc.html')}
${task('warn', 2, 'Contracts awaiting signature', 'Priya Sharma, Daniel Kim · sent 6 days ago', '', 'Main.dc.html')}
${task('warn', 4, 'H&S acknowledgements outstanding', 'Site induction v3 · Aroha Ngata, Ana Lemalu and 2 more', '', 'HsDocumentDetail.dc.html')}
</div>` })}
</div>
<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(380px, 1fr)); gap: 20px; align-items: start">
${card({ title: 'Site allocation', aside: link('Sites', 'Sites.dc.html'), body: `<ul style="margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 12px">
${siteCounts.map(([s, n]) => `<li style="display: grid; grid-template-columns: 120px minmax(0, 1fr) 28px; align-items: center; gap: 12px"><span style="font-weight: 500">${s}</span><span style="height: 8px; border-radius: 4px; background: #F1F0EC; overflow: hidden"><span style="display: block; height: 100%; width: ${Math.round((n / maxSite) * 100)}%; border-radius: 4px; background: ${T.accent}"></span></span><span style="text-align: right; font-weight: 600; font-variant-numeric: tabular-nums">${n}</span></li>`).join('\n')}
<li style="display: grid; grid-template-columns: 120px minmax(0, 1fr) 28px; align-items: center; gap: 12px; padding-top: 12px; border-top: 1px solid #F1F0EC"><span style="font-weight: 500; color: ${T.warn[0]}">Not assigned</span><span style="font-size: 13px; color: ${T.muted}">Daniel Kim, Ana Lemalu, Lucas Nguyen</span><span style="text-align: right; font-weight: 600; color: ${T.warn[0]}">${unassigned}</span></li>
</ul>` })}
${card({ title: 'Recent activity', aside: link('View all'), pad: false, body: `<ol style="margin: 0; padding: 4px 0; list-style: none">
${[['PS', 'Priya Sharma', 'submitted her onboarding details', '2h'], ['AN', 'Aroha Ngata', 'signed her employment agreement', '5h'], ['LC', 'Liam Chen', 'was assigned to Penrose', '1d'], ['TW', 'Tom Williams', 'acknowledged Site induction v3', '1d'], ['MT', 'Mere Tipene', 'started offboarding', '2d']]
  .map(([i, w, t, when]) => `<li style="display: flex; align-items: center; gap: 12px; padding: 9px 20px">${avatar(i, 28)}<span style="flex: 1; min-width: 0"><span style="font-weight: 600">${w}</span> <span style="color: ${T.text2}">${t}</span></span><span style="font-size: 13px; color: ${T.muted}; font-variant-numeric: tabular-nums">${when}</span></li>`).join('\n')}
</ol>` })}
</div>`
page({ file: 'Dashboard.dc.html', title: 'Dashboard', active: 'dashboard', main: dashboard, h: 980 })

// ---------- Employees list ----------
const tabsDef = [['current', 'Current', 20], ['active', 'Active', 16], ['onboarding', 'Onboarding', 3], ['offboarding', 'Offboarding', 1], ['inactive', 'Inactive', 2]]
const list = `${pageHead({ title: 'Employees', meta: `<span style="font-size: 15px; color: ${T.muted}; font-variant-numeric: tabular-nums">20</span>` })}
<section style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; overflow: hidden">
<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 12px; padding: 0 16px 0 12px; border-bottom: 1px solid ${T.border}">
<div role="group" aria-label="Filter by status" style="display: flex; flex-wrap: wrap; gap: 2px">
<sc-for list="{{tabs}}" as="tab" hint-placeholder-count="5"><button type="button" aria-pressed="{{tab.pressed}}" onClick="{{tab.pick}}" style="{{tab.style}}">{{tab.label}}<span style="font-size: 12px; font-weight: 500; color: ${T.muted}; font-variant-numeric: tabular-nums">{{tab.count}}</span></button></sc-for>
</div>
<div style="margin-left: auto; display: flex; flex-wrap: wrap; align-items: center; gap: 8px; padding: 8px 0">
<label style="display: flex; align-items: center; gap: 8px; height: 36px; width: 260px; max-width: 100%; box-sizing: border-box; padding: 0 10px; border: 1px solid ${T.borderStrong}; border-radius: ${T.r.control}; color: ${T.muted}">${icon(I.search)}<input type="search" aria-label="Search employees" placeholder="Search name or position" style="flex: 1; min-width: 0; border: none; outline: none; font: inherit; color: ${T.text}; background: transparent"></label>
<select aria-label="Filter by site" style="height: 36px; padding: 0 10px; border: 1px solid ${T.borderStrong}; border-radius: ${T.r.control}; background: ${T.surface}; font: inherit; color: ${T.text}"><option>All sites</option>${siteCounts.map(([s]) => `<option>${s}</option>`).join('')}<option>Not assigned</option></select>
</div>
</div>
${table([['Name', 30], ['Position', 18], ['Sites', 24], ['Status', 14], ['Start date', 14]], people.map(([n, pos, sites, st, start]) => [
  `<div style="display: flex; align-items: center; gap: 10px">${avatar(initials(n), 28)}<a class="name" href="EmployeeDetail.dc.html">${n}</a></div>`,
  pos,
  sites.length ? `<div style="display: flex; flex-wrap: wrap; gap: 4px">${sites.map(chip).join('')}</div>` : `<span style="color: ${T.warn[0]}; font-weight: 500">Not assigned</span>`,
  badge(statusKind[st], st),
  `<span style="font-variant-numeric: tabular-nums">${start}</span>`,
]), 820)}
</section>`
const tabVals = `const base = 'display:flex;align-items:center;gap:6px;height:48px;padding:0 10px;border:none;background:transparent;font:inherit;font-size:14px;cursor:pointer;margin-bottom:-1px;';
      const defs = ${JSON.stringify(tabsDef)};
      return { tabs: defs.map((d) => ({ label: d[1], count: String(d[2]), pressed: s.tab === d[0] ? 'true' : 'false',
        style: base + (s.tab === d[0] ? 'color:${T.text};font-weight:600;border-bottom:2px solid ${T.accent}' : 'color:${T.text2};font-weight:500;border-bottom:2px solid transparent'),
        pick: () => this.setState({ tab: d[0] }) })) };`
page({ file: 'Main.dc.html', title: 'Employees', active: 'employees', main: list, h: 1260, state: "{ tab: 'current' }", vals: tabVals })

// ---------- Employee detail ----------
const fact = (ico, label, value) => `<div style="display: flex; align-items: center; gap: 8px; min-width: 0"><span style="color: ${T.muted}; display: flex">${icon(I[ico])}</span><span style="position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0)">${label}</span><span style="font-weight: 500; overflow-wrap: anywhere">${value}</span></div>`
const history = [
  ['H&S document “Site induction” v3 assigned', '10 Dec 2026, 08:30 · System'],
  ['Employment agreement signed', '9 Dec 2026, 16:05 · Aroha Ngata'],
  ['Employment agreement sent', '8 Dec 2026, 11:20 · HR admin'],
  ['Assignment at East Tamaki ended', '30 May 2025, 17:00 · HR admin'],
  ['Status changed to Active', '3 Mar 2025, 07:55 · System'],
  ['Activated from candidate', '28 Feb 2025, 10:42 · HR admin'],
]
const hItem = ([t, m]) => `<li style="display: flex; flex-direction: column; gap: 2px; padding: 10px 0; border-top: 1px solid #F1F0EC"><span style="font-weight: 500">${esc(t)}</span><span style="font-size: 13px; color: ${T.muted}">${m}</span></li>`
const detail = `<nav aria-label="Breadcrumb" style="display: flex; align-items: center; gap: 6px; font-size: 13px; color: ${T.muted}"><a href="Main.dc.html" style="color: ${T.muted}">Employees</a><span aria-hidden="true">/</span><span>Aroha Ngata</span></nav>
<section style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; padding: 20px">
<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 16px">
${avatar('AN', 52)}
<div style="flex: 1 1 280px; min-width: 0; display: flex; flex-direction: column; gap: 4px">
<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 10px"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; letter-spacing: -0.01em">Aroha Ngata</h1>${badge('ok', 'Active')}</div>
<div style="color: ${T.text2}">Site supervisor · started 3 Mar 2025 · ${link('Candidate record', 'CandidateDetail.dc.html')}</div>
</div>
<div style="display: flex; flex-wrap: wrap; gap: 8px">${btn('secondary', 'Start offboarding')}${btn('primary', 'Edit profile', { href: 'EditProfile.dc.html' })}</div>
</div>
<div style="display: flex; flex-wrap: wrap; gap: 12px 32px; margin-top: 16px; padding-top: 16px; border-top: 1px solid #F1F0EC">
${fact('phone', 'Phone', '021 555 0142')}${fact('mail', 'Email', 'aroha.ngata@example.co.nz')}${fact('pin', 'Sites', `<span style="display: inline-flex; gap: 4px">${chip('Auckland CBD')}${chip('Penrose')}</span>`)}
</div>
</section>
${alert('warn', 'Site induction v3 is waiting for acknowledgement', 'Assigned 10 Dec 2026. Aroha needs to open her H&amp;S link to acknowledge it.', btn('secondary', 'Copy a new link', { size: 'sm' }))}
<div style="display: flex; flex-wrap: wrap; gap: 20px; align-items: flex-start">
<div style="flex: 2 1 560px; min-width: 0; display: flex; flex-direction: column; gap: 20px">
${card({ title: 'Site assignments', aside: btn('secondary', 'Assign to a site', { size: 'sm', ico: 'plus' }), pad: false, body: table([['Site', 26], ['Role at site', 24], ['Start', 16], ['End', 14], ['Status', 12], ['<span style="position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0)">Actions</span>', 8, 'right']], [
  [link('Auckland CBD', 'SiteDetail.dc.html'), 'Supervisor', '3 Mar 2025', dim('Ongoing'), badge('ok', 'Active'), btn('ghost', 'End', { size: 'sm', label: 'End assignment at Auckland CBD' })],
  [link('Penrose', 'SiteDetail.dc.html'), 'Relief supervisor', '2 Jun 2025', dim('Ongoing'), badge('ok', 'Active'), btn('ghost', 'End', { size: 'sm', label: 'End assignment at Penrose' })],
  [link('East Tamaki', 'SiteDetail.dc.html'), 'Team member', '3 Mar 2025', '30 May 2025', badge('neutral', 'Ended'), '<br>'],
], 600) })}
${card({ title: 'Contracts', aside: btn('secondary', 'Upload contract', { size: 'sm', ico: 'plus' }), pad: false, body: table([['Title', 40], ['Status', 18], ['Sent', 14], ['Signed', 14], ['File', 14, 'right']], [
  ['Individual employment agreement', badge('ok', 'Signed'), '8 Dec 2026', '9 Dec 2026', link('Download')],
], 600) })}
${card({ title: 'H&S documents', aside: `<span style="font-size: 13px; color: ${T.muted}">1 of 3 outstanding</span>`, pad: false, body: table([['Title', 38], ['Version', 12], ['Status', 18], ['Assigned', 16], ['Acknowledged', 16]], [
  ['Site induction', 'v3', badge('warn', 'Waiting'), '10 Dec 2026', dim('Not yet')],
  ['Forklift safety', 'v1', badge('ok', 'Acknowledged'), '2 Jun 2025', '3 Jun 2025'],
  ['Site induction', 'v2', badge('neutral', 'Superseded', false), '3 Mar 2025', '4 Mar 2025'],
], 600) })}
${card({ title: 'Documents', aside: btn('secondary', 'Upload document', { size: 'sm', ico: 'plus' }), pad: false, body: table([['File', 44], ['Type', 22], ['Uploaded', 18], ['<span style="position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0)">Download</span>', 16, 'right']], [
  ['passport-aroha-ngata.pdf', 'Proof of identity', '26 Feb 2025', link('Download')],
  ['forklift-licence.jpg', 'Licence', '1 Jun 2025', link('Download')],
], 600) })}
</div>
<div style="flex: 1 1 300px; min-width: 0; display: flex; flex-direction: column; gap: 20px">
${card({ title: 'Personal details', body: `<dl style="margin: -8px 0 0">${row('Date of birth', '14 Aug 1990')}${row('Address', '12 Kauri Street, Ponsonby, Auckland 1011')}</dl>` })}
${card({ title: 'Emergency contact', body: `<dl style="margin: -8px 0 0">${row('Name', 'Hemi Ngata')}${row('Relationship', 'Partner')}${row('Phone', '022 555 0198')}</dl>` })}
${card({ title: 'Payroll & right to work', aside: badge('neutral', 'Read-only', false), body: `<dl style="margin: -8px 0 0">${row('Right to work', 'NZ citizen')}${row('IRD number', '<span style="font-variant-numeric: tabular-nums">123-456-789</span>')}${row('Tax code', 'M')}${row('KiwiSaver', 'Enrolled · 3%')}${row('Bank account', '<span style="font-variant-numeric: tabular-nums">12-3456-0123456-00</span>')}</dl>` })}
${card({ title: 'History', body: `<ol style="margin: -10px 0 0; padding: 0; list-style: none">${history.slice(0, 3).map(hItem).join('')}
<sc-if value="{{showAll}}" hint-placeholder-val="{{ false }}">${history.slice(3).map(hItem).join('')}</sc-if></ol>
<button type="button" onClick="{{toggleHistory}}" style="margin-top: 8px; height: 32px; padding: 0; border: none; background: transparent; font: inherit; font-weight: 500; color: ${T.accent}; cursor: pointer">{{historyLabel}}</button>` })}
</div>
</div>`
page({ file: 'EmployeeDetail.dc.html', title: 'Employee detail', active: 'employees', main: detail, h: 1400, state: '{ showAll: false }',
  vals: `return { showAll: s.showAll, historyLabel: s.showAll ? 'Show less' : 'Show all ${history.length} events', toggleHistory: () => this.setState({ showAll: !s.showAll }) };` })

// ---------- Design system ----------
const sw = (name, hex, role, fg) => `<div style="display: flex; flex-direction: column; gap: 6px; min-width: 0"><div style="height: 48px; border-radius: 8px; background: ${hex}; border: 1px solid ${T.border}${fg ? `; color: ${fg}; display: flex; align-items: center; justify-content: center; font-weight: 600` : ''}">${fg ? 'Aa' : ''}</div><div style="font-weight: 600; font-size: 13px">${name}</div><div style="font-size: 12px; color: ${T.muted}">${hex} · ${role}</div></div>`
const grid = (min, inner) => `<div style="display: grid; grid-template-columns: repeat(auto-fill, minmax(${min}px, 1fr)); gap: 16px">${inner}</div>`
const sub = (t) => `<h3 style="margin: 0 0 12px; font-size: 13px; font-weight: 600; color: ${T.text2}">${t}</h3>`
const typeRows = [
  ['Page title', 22, 28, 600, T.text, 'Employees'],
  ['Section heading', 15, 22, 600, T.text, 'Site assignments'],
  ['Field value / body', 14, 20, 500, T.text, '021 555 0142'],
  ['Body text', 14, 20, 400, T.text2, 'Assigned 10 Dec 2026 by HR admin'],
  ['Field label / metadata', 12, 16, 400, T.muted, 'Date of birth'],
  ['Table header', 12, 16, 500, T.muted, 'Start date'],
  ['Stat number', 28, 32, 600, T.text, '16'],
]
const ds = `${pageHead({ title: 'Design system', meta: `<span style="color: ${T.muted}">Tokens and components shared by every screen</span>` })}
${card({ title: 'Colour', body: `${sub('Surfaces & lines')}${grid(150, [sw('Background', T.bg, 'app canvas, sidebar'), sw('Surface', T.surface, 'cards, tables'), sw('Subtle', T.subtle, 'table header, hover'), sw('Border', T.border, 'cards, dividers'), sw('Border strong', T.borderStrong, 'inputs, secondary buttons')].join(''))}
<div style="height: 20px"></div>${sub('Text & accent')}${grid(150, [sw('Text', T.text, 'titles, values · 15.6:1'), sw('Text secondary', T.text2, 'body · 7.8:1'), sw('Text muted', T.muted, 'labels, meta · 5.3:1'), sw('Accent', T.accent, 'primary action, links · 7.9:1', '#FFFFFF'), sw('Accent soft', T.accentSoft, 'avatars, selection')].join(''))}
<div style="height: 20px"></div>${sub('Status: always with a text label')}${grid(150, [['Success', 'ok', 'active, signed'], ['Warning', 'warn', 'pending, waiting'], ['Danger', 'bad', 'overdue, failed, expired'], ['Info', 'info', 'ready, sent'], ['Neutral', 'neutral', 'ended, inactive']].map(([n, k, r]) => `<div style="display: flex; flex-direction: column; gap: 6px"><div style="height: 48px; border-radius: 8px; background: ${T[k][1]}; border: 1px solid ${T[k][2]}; color: ${T[k][0]}; display: flex; align-items: center; justify-content: center; font-weight: 600">${T[k][0]}</div><div style="font-weight: 600; font-size: 13px">${n}</div><div style="font-size: 12px; color: ${T.muted}">${r}</div></div>`).join(''))}` })}
<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(420px, 1fr)); gap: 20px; align-items: start">
${card({ title: 'Typography · Inter', pad: false, body: typeRows.map(([n, size, lh, w, c, ex]) => `<div style="display: flex; align-items: baseline; gap: 16px; padding: 12px 20px; border-top: 1px solid #F1F0EC"><span style="flex: 0 0 150px; font-size: 12px; color: ${T.muted}">${n}<br>${size}/${lh} · ${w}</span><span style="font-size: ${size}px; line-height: ${lh}px; font-weight: ${w}; color: ${c}">${ex}</span></div>`).join('') })}
${card({ title: 'Spacing, radius, elevation', body: `<dl style="margin: -8px 0 0">${row('Spacing', '4 · 8 · 12 · 16 · 20 · 24 · 32 px')}${row('Page padding', '24 px top, 32 px sides')}${row('Card padding', '16 × 20 px; header 52 px')}${row('Radius', 'Controls 6 · cards 10 · badges round')}${row('Borders', '1 px Border; inputs Border strong')}${row('Shadows', 'None on cards; overlay only for menus and dialogs')}${row('Row height', 'Tables 44 px · nav items 36 px')}</dl>` })}
${card({ title: 'Buttons', body: `<div style="display: flex; flex-wrap: wrap; gap: 8px; align-items: center">${btn('primary', 'Edit profile')}${btn('secondary', 'Start offboarding')}${btn('ghost', 'Cancel')}${btn('danger', 'Cancel contract')}</div>
<div style="display: flex; flex-wrap: wrap; gap: 8px; align-items: center; margin-top: 12px">${btn('primary', 'Save', { size: 'sm' })}${btn('secondary', 'Assign to a site', { size: 'sm', ico: 'plus' })}${btn('ghost', 'End', { size: 'sm' })}</div>
<p style="margin: 12px 0 0; font-size: 13px; color: ${T.muted}">One primary button per page area. Destructive actions confirm in a dialog.</p>` })}
${card({ title: 'Status badges', body: `<div style="display: flex; flex-wrap: wrap; gap: 8px">${badge('ok', 'Active')}${badge('warn', 'Onboarding')}${badge('warn', 'Waiting')}${badge('bad', 'Expired')}${badge('info', 'Sent')}${badge('neutral', 'Inactive')}${badge('neutral', 'Superseded', false)}</div>
<p style="margin: 12px 0 0; font-size: 13px; color: ${T.muted}">One StatusBadge component maps each domain status to a tone; feature code never picks colours.</p>` })}
${card({ title: 'Fields', body: `<dl style="margin: 0; display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px">${field('Phone', '021 555 0142')}${field('Start date', '3 Mar 2025')}</dl>
<dl style="margin: 12px 0 0">${row('Tax code', 'M')}${row('Address', '12 Kauri Street, Ponsonby')}</dl>
<div style="display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px; margin-top: 16px">
<label style="display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 500">Position<input value="Site supervisor" style="height: 36px; padding: 0 10px; border: 1px solid ${T.borderStrong}; border-radius: ${T.r.control}; font: inherit; font-weight: 400; color: ${T.text}"><span style="font-size: 12px; font-weight: 400; color: ${T.muted}">Shown on contracts</span></label>
<label style="display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 500">Phone<input value="021 55" aria-invalid="true" style="height: 36px; padding: 0 10px; border: 1px solid ${T.bad[0]}; border-radius: ${T.r.control}; font: inherit; font-weight: 400; color: ${T.text}"><span style="font-size: 12px; font-weight: 500; color: ${T.bad[0]}">Enter a full phone number</span></label>
</div>` })}
${card({ title: 'File upload', body: `<div style="display: flex; flex-direction: column; gap: 16px">${fileField('File (PDF or Word)', 'PDF or Word (.docx), up to 10 MB')}${fileField('Word file (.docx)', '', { file: 'Standard casual agreement v4.docx', size: '84 KB · Word' })}${fileField('File (PDF or Word)', 'PDF or Word (.docx), up to 10 MB', { file: 'Site induction scan.png', size: '2.4 MB · PNG image', error: 'Only PDF and Word (.docx) files are accepted.' })}</div>
<p style="margin: 12px 0 0; font-size: 13px; color: ${T.muted}">The whole zone opens the file picker and accepts a dropped file. A chosen file shows its name and size; the client checks type and size, the server checks the content.</p>` })}
${card({ title: 'Alerts', body: `<div style="display: flex; flex-direction: column; gap: 10px">${alert('info', 'Contract sent', 'Liam will get an email with a signing link.')}${alert('warn', 'Acknowledgement outstanding', 'Site induction v3, assigned 10 Dec 2026.')}${alert('bad', 'Work visa expired', 'Expired 2 Dec 2026. Update the right-to-work details.')}</div>` })}
${card({ title: 'Tabs & empty state', pad: false, body: `<div style="display: flex; gap: 2px; padding: 0 12px; border-bottom: 1px solid ${T.border}"><span style="display: flex; align-items: center; gap: 6px; height: 44px; padding: 0 10px; font-weight: 600; border-bottom: 2px solid ${T.accent}; margin-bottom: -1px">Current <span style="font-size: 12px; color: ${T.muted}">20</span></span><span style="display: flex; align-items: center; gap: 6px; height: 44px; padding: 0 10px; font-weight: 500; color: ${T.text2}">Inactive <span style="font-size: 12px; color: ${T.muted}">2</span></span></div>
${empty('No contracts yet', 'Upload a signed contract or send one from a template.', btn('secondary', 'Upload contract', { size: 'sm', ico: 'plus' }))}` })}
</div>`
page({ file: 'DesignSystem.dc.html', title: 'Design system', active: '', main: ds, h: 2300 })

export { people, statusKind, initials, siteCounts }
