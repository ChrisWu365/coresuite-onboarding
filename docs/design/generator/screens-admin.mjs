// Slice 24: contract templates, H&S documents, email outbox, email templates and sites.
import { T, I, icon, badge, chip, btn, card, row, table, alert, avatar, link, dim, pageHead, page, esc, tabsStatic, listCard, searchBox, fieldGrid, input, sr, lit } from './build.mjs'

const crumbs = (items) => `<nav aria-label="Breadcrumb" style="display: flex; align-items: center; gap: 6px; font-size: 13px; color: ${T.muted}">${items.map(([t, h]) => h ? `<a href="${h}" style="color: ${T.muted}">${t}</a>` : `<span>${t}</span>`).join('<span aria-hidden="true">/</span>')}</nav>`
const head = (title, meta, actions) => `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 12px"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; letter-spacing: -0.01em">${title}</h1>${meta}<div style="margin-left: auto; display: flex; flex-wrap: wrap; gap: 8px">${actions}</div></div>`
const num = (n) => `<span style="font-variant-numeric: tabular-nums">${n}</span>`
const latest = `<span style="margin-left: 6px; display: inline-flex; align-items: center; height: 20px; padding: 0 6px; border-radius: 4px; background: ${T.accentSoft}; color: ${T.accent}; font-size: 11px; font-weight: 600">Latest</span>`
const plain = (bodyHtml) => `<section style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; overflow: hidden">${bodyHtml}</section>`

// ---------- contract templates ----------
page({ file: 'ContractTemplates.dc.html', title: 'Contract templates', active: 'contracts', h: 480, main: `${pageHead({ title: 'Contract templates', actions: btn('primary', 'Upload template', { ico: 'plus' }) })}
${plain(table([['Title', 44], ['Latest version', 16], ['Published', 22], ['Status', 18]], [
  [`<a class="name" href="ContractTemplateDetail.dc.html">Standard casual agreement</a>`, 'v3', '2 Dec 2026, 10:14', badge('ok', 'Active')],
  [`<a class="name" href="ContractTemplateDetail.dc.html">Fixed-term agreement</a>`, 'v1', '18 Nov 2026, 15:40', badge('ok', 'Active')],
  [`<a class="name" href="ContractTemplateDetail.dc.html">Casual agreement (2025)</a>`, 'v2', '3 Mar 2025, 09:02', badge('neutral', 'Inactive')],
], 640))}
<p style="margin: 0; font-size: 13px; color: ${T.muted}">New candidates get the template chosen when they are invited. ${link('Download sample template')}</p>` })

page({ file: 'ContractTemplateDetail.dc.html', title: 'Contract template', active: 'contracts', h: 560, main: `${crumbs([['Contract templates', 'ContractTemplates.dc.html'], ['Standard casual agreement']])}
${head('Standard casual agreement', badge('ok', 'Active'), btn('secondary', 'Deactivate') + btn('primary', 'Upload new version', { ico: 'plus' }))}
${card({ title: 'Version history', aside: `<span style="font-size: 13px; color: ${T.muted}">3 versions</span>`, pad: false, body: table([['Version', 16], ['File', 34], ['Published', 20], ['Published by', 18], [sr('Download'), 12, 'right']], [
  [`v3${latest}`, 'standard-casual-agreement-v3.docx', '2 Dec 2026, 10:14', 'hr.admin', link('Download')],
  ['v2', 'standard-casual-agreement-v2.docx', '14 Aug 2026, 16:30', 'hr.admin', link('Download')],
  ['v1', 'standard-casual-agreement.docx', '3 Mar 2025, 09:02', 'hr.admin', link('Download')],
], 640) })}
${alert('info', 'Uploading a new version', lit('A .docx of up to 10 MB with merge tags such as {{legal_full_name}}. Preview it with sample data before you publish.'))}` })

// ---------- H&S documents ----------
page({ file: 'HsDocuments.dc.html', title: 'H&S documents', active: 'hs', h: 520, main: `${pageHead({ title: 'H&amp;S documents', actions: btn('primary', 'Upload H&S document', { ico: 'plus', href: 'HsUpload.dc.html' }) })}
${plain(table([['Title', 34], ['Current version', 14], ['Mandatory', 12], ['Status', 14], ['Pending', 13, 'right'], ['Acknowledged', 13, 'right']], [
  [`<a class="name" href="HsDocumentDetail.dc.html">Site induction</a>`, 'v3', 'Yes', badge('ok', 'Active'), `<span style="color: ${T.warn[0]}; font-weight: 600">4</span>`, num(14)],
  [`<a class="name" href="HsDocumentDetail.dc.html">Forklift safety</a>`, 'v1', 'Yes', badge('ok', 'Active'), num(0), num(6)],
  [`<a class="name" href="HsDocumentDetail.dc.html">Chiller and cold-store safety</a>`, 'v2', 'Yes', badge('ok', 'Active'), `<span style="color: ${T.warn[0]}; font-weight: 600">1</span>`, num(17)],
  [`<a class="name" href="HsDocumentDetail.dc.html">Manual handling guide</a>`, 'v1', 'No', badge('ok', 'Active'), num(0), num(9)],
  [`<a class="name" href="HsDocumentDetail.dc.html">Hazard register 2025</a>`, 'v4', 'No', badge('neutral', 'Inactive'), dim('—'), num(12)],
], 760))}
<p style="margin: 0; font-size: 13px; color: ${T.muted}">${link('Download sample document')}</p>` })

const quiz = [
  ['Where is the nearest assembly point for the chiller building?', ['Car park by the main gate', 'Loading bay 3', 'Staff room'], 0],
  ['Who do you report a near miss to?', ['A co-worker', 'Your site supervisor, the same shift', 'Nobody if no one was hurt'], 1],
  ['When must you wear hearing protection?', ['Only when the forklifts run', 'In every area marked with the blue sign', 'Never'], 1],
  ['What do you do before entering a cold store?', ['Tell your supervisor and check the door release', 'Prop the door open', 'Nothing'], 0],
]
const quizView = `<ol style="margin: 0; padding: 0 0 0 20px; display: flex; flex-direction: column; gap: 14px">${quiz.map(([q, opts, ok]) => `<li style="padding-left: 4px"><div style="font-weight: 500; margin-bottom: 6px">${q}</div><ul style="margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 4px">${opts.map((o, i) => `<li style="display: flex; align-items: center; gap: 8px; color: ${i === ok ? T.ok[0] : T.text2}; font-weight: ${i === ok ? 600 : 400}">${i === ok ? icon('<path d="m5 12 5 5 9-10"></path>', 16, 'currentColor', 2.25) : `<span style="width: 16px; display: inline-flex; justify-content: center">○</span>`}${o}${i === ok ? sr(' (correct)') : ''}</li>`).join('')}</ul></li>`).join('')}</ol>`
page({ file: 'HsDocumentDetail.dc.html', title: 'H&S document', active: 'hs', h: 1240, main: `${crumbs([['H&amp;S documents', 'HsDocuments.dc.html'], ['Site induction']])}
${head('Site induction', badge('ok', 'Active'), btn('secondary', 'Deactivate') + btn('secondary', 'Assign', { href: 'HsAssign.dc.html' }) + btn('primary', 'Publish new version', { ico: 'plus', href: 'HsUpload.dc.html' }))}
<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: 12px">
${[['Current version', 'v3', ''], ['Mandatory', 'Yes', ''], ['Pending', '4', T.warn[0]], ['Acknowledged', '14', '']].map(([l, v, c]) => `<div style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; padding: 14px 16px"><div style="font-size: 13px; font-weight: 500; color: ${T.text2}">${l}</div><div style="font-size: 24px; line-height: 30px; font-weight: 600; ${c ? `color: ${c}` : ''}">${v}</div></div>`).join('')}
</div>
${card({ title: 'Description', body: `<p style="margin: 0; color: ${T.text2}">Site rules, emergency procedures and hazards for every worker at our Auckland sites. Every new worker reads it during onboarding and again when a new version is published.</p>` })}
${card({ title: 'Quiz · version 3', aside: `<span style="font-size: 13px; color: ${T.muted}">4 questions</span>`, body: quizView })}
${card({ title: 'Version history', pad: false, body: table([['Version', 14], ['File', 34], ['Source', 12], ['Quiz', 14], ['Size', 10], ['Published', 16], [sr('Download'), 10, 'right']], [
  [`v3${latest}`, 'site-induction-v3.pdf', chip('Word'), '4 questions', '1.2 MB', '10 Dec 2026', link('Download')],
  ['v2', 'site-induction-v2.pdf', chip('PDF'), '3 questions', '980 KB', '3 Mar 2025', link('Download')],
  ['v1', 'site-induction.pdf', chip('PDF'), dim('No quiz'), '960 KB', '20 Jan 2025', link('Download')],
], 760) })}` })

// ---------- email outbox ----------
const kindRow = (kind, name, who, status, attempts, created, next, sent, error) => [
  kind,
  `<span style="display: flex; flex-wrap: wrap; align-items: center; gap: 6px"><a href="${who === 'Employee' ? 'EmployeeDetail.dc.html' : 'CandidateDetail.dc.html'}" style="font-weight: 500">${name}</a>${chip(who)}</span>`,
  `<span style="display: flex; flex-direction: column; gap: 4px; align-items: flex-start">${badge({ Pending: 'warn', Sent: 'ok', Failed: 'bad', Cancelled: 'neutral' }[status], status)}${error ? `<span style="font-size: 12px; color: ${T.bad[0]}">${error}</span>` : ''}</span>`,
  num(attempts), num(created), next ? num(next) : dim('—'), sent ? num(sent) : dim('—'),
  status === 'Failed' ? btn('secondary', 'Retry', { size: 'sm' }) : '<br>',
]
page({ file: 'EmailOutbox.dc.html', title: 'Email outbox', active: 'outbox', h: 800, main: `${pageHead({ title: 'Email outbox', actions: btn('secondary', 'Retry all failed') })}
${alert('bad', '2 emails failed to send', 'Retry them one by one, or all at once from the header.')}
${listCard(tabsStatic([['All'], ['Pending'], ['Sent'], ['Failed', 2, 'bad'], ['Cancelled']]), '', `${table([['Kind', 17], ['Recipient', 20], ['Status', 19], ['Attempts', 8], ['Created', 11], ['Next attempt', 10], ['Sent', 9], [sr('Actions'), 6, 'right']], [
  kindRow('Contract notification', 'Daniel Kim', 'Employee', 'Failed', 5, '12 Dec, 08:02', null, null, 'Mailbox does not exist'),
  kindRow('Employee onboarding invitation', 'Ana Lemalu', 'Candidate', 'Failed', 5, '11 Dec, 16:40', null, null, 'Rate limited by provider'),
  kindRow('H&S notification', 'Aroha Ngata', 'Employee', 'Pending', 1, '12 Dec, 09:15', '12 Dec, 09:20', null),
  kindRow('Agreement signed', 'Ella Hart', 'Candidate', 'Sent', 1, '12 Dec, 10:31', null, '12 Dec, 10:31'),
  kindRow('Onboarding complete', 'Zoe Clarke', 'Candidate', 'Sent', 1, '11 Dec, 15:02', null, '11 Dec, 15:02'),
  kindRow('Link resent', 'Tama Rewi', 'Candidate', 'Cancelled', 0, '10 Dec, 12:44', null, null),
  kindRow('Agreement ready', 'Oliver Reid', 'Candidate', 'Sent', 2, '7 Dec, 13:31', null, '7 Dec, 13:36'),
], 980)}
<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 12px; padding: 12px 16px; border-top: 1px solid ${T.border}; font-size: 13px; color: ${T.text2}"><span style="font-variant-numeric: tabular-nums">Showing 1–25 of 64</span><span style="margin-left: auto; display: flex; gap: 8px">${btn('secondary', 'Previous', { size: 'sm' })}${btn('secondary', 'Next', { size: 'sm' })}</span></div>`)}` })

// ---------- email templates ----------
const templates = [
  ['Default', '—', 'Layout around every email', '2 Dec 2026 · hr.admin@example.co.nz'],
  ['Employee onboarding invitation', 'Please complete your candidate details', '', 'Predefined'],
  ['Contract notification', 'Your employment contract: {{ContractTitle}}', '', 'Predefined'],
  ['H&S notification', 'Your health and safety documents', '', '28 Nov 2026 · hr.admin@example.co.nz'],
  ['Link resent', 'Your new personal link', '', 'Predefined'],
  ['Agreement ready', 'Your employment agreement is ready', '', 'Predefined'],
  ['Agreement signed', 'Your signed employment agreement', '', 'Predefined'],
  ['Onboarding complete', 'Your onboarding is complete', '', 'Predefined'],
]
page({ file: 'EmailTemplates.dc.html', title: 'Email templates', active: 'templates', h: 560, main: `${pageHead({ title: 'Email templates' })}
${plain(table([['Template', 32], ['Subject', 40], ['Last edit', 28]], templates.map(([n, s, note, e]) => [
  `<span style="display: flex; flex-direction: column"><a class="name" href="EmailTemplateEdit.dc.html">${esc(n)}</a>${note ? `<span style="font-size: 13px; font-weight: 400; color: ${T.muted}">${note}</span>` : ''}</span>`,
  s === '—' ? dim('—') : lit(esc(s)), e === 'Predefined' ? dim('Predefined') : e,
]), 720))}` })

const chips = ['Name', 'Position', 'Link', 'ExpiresAt'].map((p) => `<span style="display: inline-flex; align-items: center; gap: 6px; height: 26px; padding: 0 8px; border-radius: ${T.r.control}; background: #F1F0EC; font-family: ui-monospace, SFMono-Regular, Menlo, monospace; font-size: 12px; color: ${T.text}">{{lb}}${p}{{rb}}${p === 'Link' ? `<span style="font-family: Inter, system-ui, sans-serif; font-weight: 600; color: ${T.bad[0]}">required</span>` : ''}</span>`).join('')
const body = 'Please complete your details for the {{Position}} role using your personal link:\n\n{{Link}}\n\nThe link expires on {{ExpiresAt}}. It takes about 15 minutes, and you can stop and come back.'
page({ file: 'EmailTemplateEdit.dc.html', title: 'Edit email template', active: 'templates', h: 760, main: `${crumbs([['Email templates', 'EmailTemplates.dc.html'], ['Employee onboarding invitation']])}
${head('Employee onboarding invitation', `<span style="color: ${T.muted}">Predefined wording</span>`, '')}
<div style="display: flex; flex-wrap: wrap; gap: 20px; align-items: flex-start">
<div style="flex: 1 1 480px; min-width: 0">${card({ title: 'Content', body: `<div style="display: flex; flex-direction: column; gap: 16px">
${input('Subject', 'Please complete your candidate details')}
${input('Body', lit(body), { textarea: true, rows: 9 })}
<div style="display: flex; flex-direction: column; gap: 8px"><span style="font-size: 13px; font-weight: 500">Placeholders</span><div style="display: flex; flex-wrap: wrap; gap: 6px">${chips}</div></div>
<div style="display: flex; flex-wrap: wrap; gap: 8px; padding-top: 16px; border-top: 1px solid #F1F0EC">${btn('primary', 'Save')}${btn('secondary', 'Preview')}${btn('secondary', 'Send me a test email')}<span style="margin-left: auto">${btn('ghost', 'Reset to predefined')}</span></div>
</div>` })}</div>
<div style="flex: 1 1 360px; min-width: 0">${card({ title: 'Preview', aside: `<span style="font-size: 13px; color: ${T.muted}">Sample data · nothing is sent</span>`, body: `<div style="display: flex; flex-direction: column; gap: 12px"><div><div style="font-size: 12px; color: ${T.muted}">Subject</div><div style="font-weight: 600">Please complete your candidate details</div></div>
<div style="padding: 16px; border: 1px solid #F1F0EC; border-radius: 8px; background: ${T.subtle}; white-space: pre-wrap; color: ${T.text}">Hello Alex Taylor,

Please complete your details for the Warehouse Operator role using your personal link:

https://example.com/apply/sample-link

The link expires on 31 December 2026 12:00 UTC. It takes about 15 minutes, and you can stop and come back.

Kind regards,
The HR team</div></div>` })}</div>
</div>` })

// ---------- sites ----------
const sites = [['Auckland CBD', '120 Albert Street, Auckland 1010', 'Active', '2 Dec 2026, 09:12'], ['Penrose', '45 Station Road, Penrose, Auckland 1061', 'Active', '28 Nov 2026, 14:30'], ['East Tamaki', '9 Springs Road, East Tamaki, Auckland 2013', 'Active', '14 Oct 2026, 11:05'], ['Head office', '1 Queen Street, Auckland 1010', 'Active', '3 Mar 2025, 08:40']]
page({ file: 'Sites.dc.html', title: 'Sites', active: 'sites', h: 480, main: `${pageHead({ title: 'Sites', meta: `<span style="font-size: 15px; color: ${T.muted}">4</span>`, actions: btn('primary', 'New site', { ico: 'plus', href: 'Forms.dc.html' }) })}
${listCard(searchBox('Search sites', 'Search name or address'), `<label style="display: flex; align-items: center; gap: 8px; font-size: 14px; color: ${T.text2}; cursor: pointer"><span style="width: 36px; height: 20px; border-radius: 999px; background: ${T.borderStrong}; position: relative; display: inline-block"><span style="position: absolute; top: 2px; left: 2px; width: 16px; height: 16px; border-radius: 999px; background: #FFFFFF"></span></span>Show inactive</label>`,
  table([['Name', 22], ['Address', 38], ['Status', 12], ['Last updated', 16], [sr('Actions'), 12, 'right']], sites.map(([n, a, st, u]) => [
    `<a class="name" href="SiteDetail.dc.html">${n}</a>`, a, badge('ok', st), num(u),
    `<span style="display: inline-flex; gap: 4px">${btn('ghost', 'Edit', { size: 'sm', label: `Edit ${n}` })}${btn('ghost', 'Deactivate', { size: 'sm', label: `Deactivate ${n}` })}</span>`,
  ]), 760))}` })

page({ file: 'SiteDetail.dc.html', title: 'Site', active: 'sites', h: 760, main: `${crumbs([['Sites', 'Sites.dc.html'], ['Penrose']])}
${head('Penrose', badge('ok', 'Active'), btn('secondary', 'Edit site'))}
${card({ title: 'Details', body: fieldGrid([['Address', '45 Station Road, Penrose, Auckland 1061'], ['People assigned', '6 active'], ['Updated', '28 Nov 2026, 14:30']]) })}
${card({ title: 'Assignments', aside: btn('primary', 'Assign employee', { size: 'sm', ico: 'plus' }), pad: false, body: table([['Employee', 22], ['Position', 18], ['Role at site', 18], ['Start', 13], ['End', 11], ['Status', 10], [sr('Actions'), 8, 'right']], [
  ...[['Aroha Ngata', 'Site supervisor', 'Relief supervisor', '2 Jun 2025'], ['Liam Chen', 'Forklift operator', 'Forklift operator', '12 May 2025'], ['Mere Tipene', 'Team leader', 'Team leader', '20 Jan 2025'], ['Ruby Martin', 'Picker packer', '', '9 Mar 2026'], ['Sam Patel', 'Forklift operator', '', '14 Apr 2025'], ['Isla Brown', 'Picker packer', '', '19 Jan 2026']]
    .map(([n, p, r, s]) => [`<a class="name" href="EmployeeDetail.dc.html">${n}</a>`, p, r || dim('—'), num(s), dim('Ongoing'), badge('ok', 'Active'), btn('ghost', 'End', { size: 'sm', label: `End assignment of ${n}` })]),
  [`<a class="name" href="EmployeeDetail.dc.html">Ben Taylor</a>`, 'Labourer', dim('—'), num('2 Feb 2026'), num('30 Jun 2026'), badge('neutral', 'Ended'), '<br>'],
], 820) })}` })
