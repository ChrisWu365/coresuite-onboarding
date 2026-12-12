// Slice 22: candidates list and candidate detail.
import { T, I, icon, badge, chip, btn, card, row, table, alert, avatar, link, dim, pageHead, page, esc, tabsStatic, listCard, searchBox, fieldGrid } from './build.mjs'

const candStatus = {
  Invited: 'warn', 'Details submitted': 'warn', 'Pending review': 'warn', 'Contract ready': 'warn',
  'Contract signed': 'ok', 'Ready for activation': 'ok', Active: 'ok', Rejected: 'bad',
}
// What happens next, by status: admin work in the accent colour, waiting on the candidate in muted text.
const nextStep = {
  Invited: ['Waiting for details', false], 'Pending review': ['Review details', true], 'Contract ready': ['Waiting for signature', false],
  'Contract signed': ['Waiting for H&S induction', false], 'Ready for activation': ['Activate worker', true], Active: ['Done', false], Rejected: ['Closed', false],
}
const candidates = [
  ['Ella Hart', 'ella.hart@example.co.nz', 'Warehouse assistant', 'Pending review', '10 Dec 2026, 14:12', '8 Dec 2026'],
  ['Jack O’Brien', 'jack.obrien@example.co.nz', 'Labourer', 'Pending review', '9 Dec 2026, 09:40', '5 Dec 2026'],
  ['Kiri Moana', 'kiri.moana@example.co.nz', 'Picker packer', 'Pending review', '11 Dec 2026, 18:03', '9 Dec 2026'],
  ['Zoe Clarke', 'zoe.clarke@example.co.nz', 'Cleaner', 'Ready for activation', '4 Dec 2026, 11:20', '1 Dec 2026'],
  ['Leo Fraser', 'leo.fraser@example.co.nz', 'Forklift operator', 'Ready for activation', '3 Dec 2026, 16:45', '30 Nov 2026'],
  ['Maya Singh', 'maya.singh@example.co.nz', 'Driver', 'Contract signed', '6 Dec 2026, 10:05', '2 Dec 2026'],
  ['Oliver Reid', 'oliver.reid@example.co.nz', 'Labourer', 'Contract ready', '7 Dec 2026, 13:30', '3 Dec 2026'],
  ['Hana Kato', 'hana.kato@example.co.nz', 'Picker packer', 'Contract ready', '8 Dec 2026, 08:55', '4 Dec 2026'],
  ['Tama Rewi', 'tama.rewi@example.co.nz', 'Labourer', 'Invited', null, '1 Dec 2026'],
  ['Ava Morgan', 'ava.morgan@example.co.nz', 'Cleaner', 'Invited', null, '11 Dec 2026'],
  ['Priya Sharma', 'priya.sharma@example.co.nz', 'Warehouse assistant', 'Active', '26 Nov 2026, 12:10', '20 Nov 2026'],
  ['Josh King', 'josh.king@example.co.nz', 'Labourer', 'Rejected', '18 Nov 2026, 15:22', '15 Nov 2026'],
]
const counts = (st) => candidates.filter((c) => c[3] === st).length
const initials = (n) => n.split(' ').map((p) => p[0]).join('').replace('’', '')

const list = `${pageHead({ title: 'Candidates', meta: `<span style="font-size: 15px; color: ${T.muted}">${candidates.length}</span>`, actions: btn('primary', 'New candidate', { ico: 'plus', href: 'NewCandidate.dc.html' }) })}
${listCard(tabsStatic([['All', candidates.length], ['Invited', counts('Invited')], ['Details submitted', 0], ['Pending review', counts('Pending review'), 'warn'], ['Contract ready', counts('Contract ready')], ['Contract signed', counts('Contract signed')], ['Ready for activation', counts('Ready for activation'), 'warn'], ['Active', counts('Active')], ['Rejected', counts('Rejected')]]),
  searchBox('Search candidates', 'Search name, email or position'),
  table([['Name', 30], ['Job role', 16], ['Status', 16], ['Next step', 16], ['Submitted', 12], ['Created', 10]], candidates.map(([n, e, role, st, sub, created]) => {
    const [next, mine] = nextStep[st]
    return [
      `<div style="display: flex; align-items: center; gap: 10px">${avatar(initials(n), 28)}<span style="display: flex; flex-direction: column; min-width: 0"><a class="name" href="CandidateDetail.dc.html">${n}</a><span style="font-size: 13px; font-weight: 400; color: ${T.muted}">${e}</span></span></div>`,
      role, badge(candStatus[st], st),
      mine ? `<span style="color: ${T.accent}; font-weight: 600">${next}</span>` : dim(next),
      sub ? `<span style="font-variant-numeric: tabular-nums">${sub.split(',')[0]}</span>` : dim('—'),
      `<span style="font-variant-numeric: tabular-nums">${created}</span>`,
    ]
  }), 900))}`
page({ file: 'Candidates.dc.html', title: 'Candidates', active: 'candidates', main: list, h: 1060 })

// ---------- candidate detail ----------
const steps = ['Invited', 'Details', 'Review', 'Agreement', 'Signed', 'Induction', 'Activated']
// skipReview: the candidate was created without "review first"; the Review step is shown as skipped, never ticked.
const stepper = (current, skipReview = false) => `<ol aria-label="Onboarding progress" style="margin: 0; padding: 0; list-style: none; display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); gap: 4px">${steps.map((s, i) => {
  if (skipReview && i === 2) return `<li style="display: flex; flex-direction: column; gap: 6px"><span style="height: 4px; border-radius: 2px; background: ${T.border}"></span><span style="font-size: 12px; font-weight: 500; color: ${T.muted}">Review skipped</span></li>`
  const done = i < current, now = i === current
  const bar = done ? T.ok[0] : now ? T.accent : T.border
  return `<li style="display: flex; flex-direction: column; gap: 6px"${now ? ' aria-current="step"' : ''}><span style="height: 4px; border-radius: 2px; background: ${bar}"></span><span style="font-size: 12px; font-weight: ${now ? 600 : 500}; color: ${now ? T.text : done ? T.text2 : T.muted}">${done ? '✓ ' : ''}${s}</span></li>`
}).join('')}</ol>`
const health = [
  ['Do you have a communicable illness or infectious disease?', 'No', '', false],
  ['Do you have a skin condition that could affect food handling?', 'No', '', false],
  ['Do you have any allergies?', 'Yes', 'Mild hay fever, managed with antihistamines.', true],
  ['Are you fit to work in chiller or cold-storage areas?', 'Yes', '', false],
  ['Are you able to do manual lifting?', 'No', 'Back injury in 2025; can lift up to 10 kg.', true],
]
const healthList = `<ul style="margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 8px">${health.map(([q, a, d, flag]) => `<li style="display: flex; gap: 12px; padding: 10px 12px; border-radius: 8px; ${flag ? `background: ${T.warn[1]}; border: 1px solid ${T.warn[2]}` : `border: 1px solid #F1F0EC`}"><span style="flex: 1; min-width: 0"><span style="display: block; color: ${T.text2}">${q}</span>${d ? `<span style="display: block; font-weight: 500; margin-top: 2px">${d}</span>` : ''}</span><span style="display: flex; align-items: flex-start; gap: 8px; flex: none"><span style="font-weight: 600">${a}</span>${flag ? badge('warn', 'Needs follow-up', false) : ''}</span></li>`).join('')}</ul>`
const group = (title, body) => `<section style="display: flex; flex-direction: column; gap: 12px; padding: 16px 20px; border-top: 1px solid #F1F0EC"><h3 style="margin: 0; font-size: 13px; font-weight: 600; color: ${T.text2}">${title}</h3>${body}</section>`
const onboarding = card({ title: 'Onboarding details', aside: `<span style="font-size: 13px; color: ${T.muted}">Submitted 10 Dec 2026, 14:12</span>`, pad: false, body: `<div style="margin-top: -1px">
${group('Identity', fieldGrid([['Legal first name', 'Ella'], ['Legal middle name', 'Rose'], ['Legal last name', 'Hart'], ['Date of birth', '2 Apr 1998'], ['Mobile phone', '021 555 0177'], ['Address', '4/18 Great South Road, Ōtāhuhu, Auckland 1062'], ['Emergency contact', 'Sam Hart · Brother'], ['Emergency phone', '027 555 0133']]))}
${group('Right to work', fieldGrid([['Status', 'Work visa'], ['Visa expiry date', '30 Jun 2027']]))}
${group('Tax and bank', fieldGrid([['IRD number', '49-091-850'], ['Tax code', 'M'], ['KiwiSaver', 'Enrolled · 3%'], ['Bank account', '12-3456-7890123-00']]))}
${group('Health declarations', healthList)}
</div>` })
const docs = card({ title: 'Documents', aside: btn('secondary', 'Upload document', { size: 'sm', ico: 'plus' }), pad: false, body: table([['Type', 26], ['File', 34], ['Size', 12], ['Uploaded', 16], ['<span style="position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0)">Download</span>', 12, 'right']], [
  ['Right to work proof', 'visa-grant-letter.pdf', '412 KB', '10 Dec 2026', link('Download')],
  ['Qualifications', 'food-safety-cert.pdf', '188 KB', '10 Dec 2026', link('Download')],
], 560) })
const evidence = (title, rows, btnLabel) => card({ title, aside: btn('secondary', btnLabel, { size: 'sm' }), body: `<dl style="margin: -8px 0 0">${rows.map(([l, v]) => row(l, v)).join('')}</dl>` })
const mono = (t) => `<span style="font-family: ui-monospace, SFMono-Regular, Menlo, monospace; font-size: 12px; font-weight: 400; color: ${T.text2}">${t}</span>`
const historyItems = [
  ['Submitted by the candidate', '10 Dec 2026, 14:12'], ['Onboarding step saved by the candidate', 'Step: Health declarations · 10 Dec 2026, 14:09'],
  ['Onboarding step saved by the candidate', 'Step: Tax and bank · 10 Dec 2026, 13:58'], ['Candidate created', 'Job: Warehouse assistant · 8 Dec 2026, 09:15'],
]
const hItem = ([t, m]) => `<li style="display: flex; flex-direction: column; gap: 2px; padding: 10px 0; border-top: 1px solid #F1F0EC"><span style="font-weight: 500">${t}</span><span style="font-size: 13px; color: ${T.muted}">${m}</span></li>`

const detail = `<nav aria-label="Breadcrumb" style="display: flex; align-items: center; gap: 6px; font-size: 13px; color: ${T.muted}"><a href="Candidates.dc.html" style="color: ${T.muted}">Candidates</a><span aria-hidden="true">/</span><span>Ella Hart</span></nav>
<section style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; padding: 20px; display: flex; flex-direction: column; gap: 16px">
<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 16px">
${avatar('EH', 52)}
<div style="flex: 1 1 280px; min-width: 0; display: flex; flex-direction: column; gap: 4px">
<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 10px"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; letter-spacing: -0.01em">Ella Hart</h1>
<sc-if value="{{review}}" hint-placeholder-val="{{ true }}">${badge('warn', 'Pending review')}</sc-if><sc-if value="{{ready}}" hint-placeholder-val="{{ false }}">${badge('ok', 'Ready for activation')}</sc-if><sc-if value="{{active}}" hint-placeholder-val="{{ false }}">${badge('ok', 'Active')}${badge('ok', 'Activated', false)}${link('Employee record', 'EmployeeDetail.dc.html')}</sc-if></div>
<div style="color: ${T.text2}">Warehouse assistant · $26.50 per hour · starts 15 Dec 2026</div>
</div>
<div style="display: flex; flex-wrap: wrap; gap: 8px">
<sc-if value="{{review}}" hint-placeholder-val="{{ true }}">${btn('danger', 'Reject')}${btn('secondary', 'Request changes')}${btn('primary', 'Approve & Generate Contract', { href: 'ActionResult.dc.html' })}</sc-if>
<sc-if value="{{ready}}" hint-placeholder-val="{{ false }}">${btn('primary', 'Activate worker')}</sc-if>
</div>
</div>
<sc-if value="{{review}}" hint-placeholder-val="{{ true }}">${stepper(2)}</sc-if><sc-if value="{{ready}}" hint-placeholder-val="{{ false }}">${stepper(6)}</sc-if><sc-if value="{{active}}" hint-placeholder-val="{{ false }}">${stepper(7, true)}</sc-if>
</section>
<sc-if value="{{review}}" hint-placeholder-val="{{ true }}">${alert('warn', '2 health answers need follow-up', 'Allergies and manual lifting. Check them before you approve.')}</sc-if>
<sc-if value="{{ready}}" hint-placeholder-val="{{ false }}">${alert('info', 'Ready to activate', 'The agreement and H&amp;S induction are signed. Activating creates the employee record and moves the documents across.')}</sc-if>
<div style="display: flex; flex-wrap: wrap; gap: 20px; align-items: flex-start">
<div style="flex: 2 1 560px; min-width: 0; display: flex; flex-direction: column; gap: 20px">
${onboarding}
<sc-if value="{{signed}}" hint-placeholder-val="{{ false }}">
${evidence('Signature', [['Signed at (New Zealand)', '12 Dec 2026, 10:31'], ['Signed at (UTC)', '11 Dec 2026, 21:31'], ['Method', 'Typed'], ['Typed name', 'Ella Rose Hart'], ['IP address', mono('203.0.113.24')], ['User agent', mono('Mozilla/5.0 (iPhone; CPU iPhone OS 18_1)…')], ['Unsigned PDF SHA-256', mono('9f2c…41ab')], ['Signed PDF SHA-256', mono('c7d0…02ee')]], 'Download signed agreement PDF')}
${evidence('H&S induction', [['Signed at (New Zealand)', '12 Dec 2026, 10:48'], ['Signed at (UTC)', '11 Dec 2026, 21:48'], ['Method', 'Drawn'], ['IP address', mono('203.0.113.24')], ['Acknowledgement PDF SHA-256', mono('5a11…9c3d')]], 'Download H&S acknowledgement PDF')}
</sc-if>
${docs}
</div>
<div style="flex: 1 1 300px; min-width: 0; display: flex; flex-direction: column; gap: 20px">
${card({ title: 'Candidate', body: `<dl style="margin: -8px 0 0">${row('Email', 'ella.hart@example.co.nz')}${row('Job role', 'Warehouse assistant')}${row('Pay rate', '$26.50 per hour')}${row('Start date', '15 Dec 2026')}${row('Review first', '{{reviewFirst}}')}${row('Created', '8 Dec 2026, 09:15')}${row('Link expires', '15 Dec 2026, 09:15')}</dl>` })}
${card({ title: 'Agreement', body: `<dl style="margin: -8px 0 0">${row('Template', 'Standard casual agreement, version 3')}${row('H&amp;S documents', `<span style="display: flex; flex-direction: column; gap: 6px"><span>Site induction, version 3<br><span style="font-size: 13px; font-weight: 400; color: ${T.muted}">{{inductionNote}}</span></span><span>Forklift safety, version 1<br><span style="font-size: 13px; font-weight: 400; color: ${T.muted}">{{forkliftNote}}</span></span></span>`)}${row('Agreement', '{{agreement}}')}</dl>
<sc-if value="{{signed}}" hint-placeholder-val="{{ false }}"><div style="margin-top: 12px">${btn('secondary', 'Download agreement PDF', { size: 'sm' })}</div></sc-if>` })}
${card({ title: 'History', body: `<ol style="margin: -10px 0 0; padding: 0; list-style: none">${historyItems.slice(0, 3).map(hItem).join('')}</ol><button type="button" style="margin-top: 8px; height: 32px; padding: 0; border: none; background: transparent; font: inherit; font-weight: 500; color: ${T.accent}; cursor: pointer">Show all ${historyItems.length} events</button>` })}
</div>
</div>`
// The candidate-detail board has a State tweak: Pending review (decide), Ready for activation (activate) or Activated
// (created without "review first": the Review step is skipped; the header links to the employee record).
const vals = `const st = this.props.state ?? 'Pending review', ready = st === 'Ready for activation', active = st === 'Activated', signed = ready || active;
      return { review: st === 'Pending review', ready, active, signed, reviewFirst: active ? 'No' : 'Yes', agreement: signed ? 'Standard casual agreement, signed, generated 11 Dec 2026' : 'Not generated yet',
        inductionNote: signed ? 'Quiz passed 12 Dec 2026, 2 attempts' : 'Not completed', forkliftNote: signed ? 'Quiz passed 12 Dec 2026, 1 attempt' : 'Not completed' };`
page({ file: 'CandidateDetail.dc.html', title: 'Candidate detail', active: 'candidates', main: detail, h: 2080, vals, props: { state: { editor: 'enum', options: ['Pending review', 'Ready for activation', 'Activated'], default: 'Pending review' } } })
