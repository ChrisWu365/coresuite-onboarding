// Slice 31: what each role sees. One interactive board: the dashed strip (prototype only) picks the role and the screen; the
// State tweak starts from a situation. Recruiter and Payroll are examples of custom roles (slice 35): they show that each
// permission for details works alone.
import { T, I, icon, badge, btn, card, row, table, alert, avatar, dim, pageHead, page, input, fieldGrid } from './build.mjs'

const when = (hole, html, placeholder = false) => `<sc-if value="{{${hole}}}" hint-placeholder-val="{{ ${placeholder} }}">${html}</sc-if>`
const click = (kind, text, hole, opts) => btn(kind, text, opts).replace('type="button"', `type="button" onClick="{{${hole}}}"`)
const lock = '<rect x="5" y="11" width="14" height="10" rx="2"></rect><path d="M8 11V8a4 4 0 0 1 8 0v3"></path>'
const eye = '<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z"></path><circle cx="12" cy="12" r="3"></circle>'

// ---------- prototype strip ----------
const pick = (list) => `<div style="display: flex; flex-wrap: wrap; gap: 4px"><sc-for list="{{${list}}}" as="o" hint-placeholder-count="4"><button type="button" aria-pressed="{{o.on}}" onClick="{{o.pick}}" style="height: 28px; padding: 0 10px; border: 1px solid {{o.line}}; border-radius: ${T.r.pill}; background: {{o.fill}}; color: {{o.ink}}; font: inherit; font-size: 12px; font-weight: 500; cursor: pointer">{{o.name}}</button></sc-for></div>`
const strip = `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; padding: 8px 12px; border: 1px dashed ${T.borderStrong}; border-radius: ${T.r.card}; font-size: 12px; color: ${T.muted}"><span style="font-weight: 600">Prototype only</span><span>Role</span>${pick('roles')}<span>Screen</span>${pick('screens')}</div>`

// ---------- withheld and masked values ----------
// Withheld: the server sent no value, so there is nothing to show and no Show button (AC-31.13).
const withheld = `<p style="margin: 0; display: flex; align-items: center; gap: 8px; font-size: 13px; color: ${T.muted}">${icon(lock, 16)}You do not have access to these details</p>`
const noAccess = `<span style="font-size: 13px; font-weight: 400; color: ${T.muted}">No access</span>`
const show = (hole) => `<button class="btn-ghost" type="button" onClick="{{${hole}.toggle}}" aria-label="{{${hole}.label}}" style="display: inline-flex; align-items: center; gap: 6px; height: 28px; padding: 0 8px; border: none; border-radius: ${T.r.control}; background: transparent; font: inherit; font-size: 13px; font-weight: 500; color: ${T.text2}; cursor: pointer">${icon(eye, 15)}{{${hole}.text}}</button>`
const group = (title, body, aside = '') => `<section style="display: flex; flex-direction: column; gap: 12px; padding: 16px 20px; border-top: 1px solid #F1F0EC"><div style="display: flex; align-items: center; gap: 8px; min-height: 28px"><h3 style="margin: 0; font-size: 13px; font-weight: 600; color: ${T.text2}">${title}</h3><span style="margin-left: auto">${aside}</span></div>${body}</section>`

// ---------- candidate ----------
const stripe = (text) => `<li style="padding: 10px 12px; border: 1px solid ${T.warn[2]}; border-radius: 8px; background: ${T.warn[1]}">${text}</li>`
const onboarding = card({ title: 'Onboarding details', aside: `<span style="font-size: 13px; color: ${T.muted}">Submitted 10 Dec 2026, 14:12</span>`, pad: false, body: `<div style="margin-top: -1px">
${group('Identity', `${fieldGrid([['Legal name', 'Ella Rose Hart'], ['Mobile phone', '021 555 0177'], ['Emergency contact', 'Sam Hart · Brother'], ['Emergency phone', '027 555 0133']])}${when('personal', fieldGrid([['Date of birth', '{{dob}}'], ['Address', '{{address}}']]), true)}${when('noPersonal', `<div style="display: flex; flex-direction: column; gap: 4px"><span style="font-size: 12px; color: ${T.muted}">Date of birth and address</span>${withheld}</div>`)}`, when('personal', show('id'), true))}
${group('Right to work', `${fieldGrid([['Status', 'Work visa']])}${when('personal', fieldGrid([['Visa expiry date', '{{visa}}']]), true)}${when('noPersonal', `<div style="display: flex; flex-direction: column; gap: 4px"><span style="font-size: 12px; color: ${T.muted}">Visa expiry date</span>${withheld}</div>`)}`, when('personal', show('work'), true))}
${group('Tax and bank', `${when('personal', fieldGrid([['IRD number', '{{ird}}'], ['Tax code', 'M'], ['KiwiSaver', 'Enrolled · 3%'], ['Bank account', '{{bank}}']]), true)}${when('noPersonal', withheld)}`, when('personal', show('tax'), true))}
${group('Health declarations', `${when('healthHidden', '<span>Completed · 2 answers need follow-up</span>', true)}${when('healthShown', `<ul style="margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 8px">${stripe('<b>Allergies:</b> Yes. Mild hay fever, managed with antihistamines.')}${stripe('<b>Manual lifting:</b> No. Back injury in 2025; can lift up to 10 kg.')}</ul>`)}${when('noHealth', withheld)}`, when('health', show('med'), true))}
</div>` })
const docs = card({ title: 'Documents', aside: when('manageCandidates', btn('secondary', 'Upload document', { size: 'sm', ico: 'plus' }), true), pad: false, body: table([['Type', 30], ['File', 40], ['Size', 14], ['', 16, 'right']], [
  ['Right to work proof', 'visa-grant-letter.pdf', '412 KB', `${when('personal', '<a href="#" style="font-weight: 500">Download</a>', true)}${when('noPersonal', noAccess)}`],
  ['Qualifications', 'food-safety-cert.pdf', '188 KB', `${when('personal', '<a href="#" style="font-weight: 500">Download</a>', true)}${when('noPersonal', noAccess)}`],
], 480) })
const hist = (t, m) => `<li style="display: flex; flex-direction: column; gap: 2px; padding: 10px 0; border-top: 1px solid #F1F0EC"><span style="font-weight: 500">${t}</span><span style="font-size: 13px; color: ${T.muted}">${m}</span></li>`
const candidate = `<nav aria-label="Breadcrumb" style="font-size: 13px; color: ${T.muted}">Candidates / Ella Hart</nav>
<section style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; padding: 20px; display: flex; flex-wrap: wrap; align-items: center; gap: 16px">${avatar('EH', 52)}
<div style="flex: 1 1 260px; min-width: 0; display: flex; flex-direction: column; gap: 4px"><div style="display: flex; flex-wrap: wrap; align-items: center; gap: 10px"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Ella Hart</h1>${when('inReview', badge('warn', 'Pending review'), true)}${when('isReady', badge('ok', 'Ready for activation'))}</div><div style="color: ${T.text2}">Warehouse assistant${when('pay', ' · $26.50 per hour', true)} · starts 15 Dec 2026</div></div>
${when('manageCandidates', `<div style="display: flex; flex-wrap: wrap; gap: 8px">${when('inReview', `${btn('danger', 'Reject')}${click('secondary', 'New link', 'newLink')}${click('secondary', 'Request changes', 'tryAction')}`, true)}${when('canApprove', btn('primary', 'Approve & Generate Contract'), true)}${when('canActivate', btn('primary', 'Activate worker'))}</div>`, true)}</section>
${when('refused', alert('bad', 'You do not have permission to do this.', 'Your role was changed to Member. Nothing was saved; the menu and buttons now follow the new role.'))}
${when('approveBlocked', alert('info', 'You cannot approve this candidate', 'Approving means checking every detail and confirming the pay rate. You do not have access to {{missing}}. Ask a colleague with full access to approve.'))}
${when('isReady', alert('info', 'Ready to activate', 'The agreement and H&amp;S induction are signed. Activating creates the employee record and moves the documents across.'))}
${when('activateBlocked', alert('info', 'You cannot activate this candidate', 'Activating checks the visa expiry date. You do not have access to personal, tax and bank details. Ask a colleague with full access to activate.'))}
${when('linkFull', alert('info', 'New link created', 'It was sent to the candidate by email. You can also copy it now; it is shown once.', `<span style="display: flex; gap: 8px"><input aria-label="Submission link" readonly value="https://hr.example.co.nz/apply/…" style="height: 36px; width: 220px; box-sizing: border-box; padding: 0 10px; border: 1px solid ${T.borderStrong}; border-radius: ${T.r.control}; font: inherit">${btn('secondary', 'Copy link')}</span>`))}
${when('linkSent', alert('info', 'New link sent', 'The link went to the candidate by email. It is not shown here because it opens details you do not have access to.', click('secondary', 'Show the failed case', 'failLink', { size: 'sm' })))}
${when('linkFailed', alert('bad', 'The link could not be sent', 'The email to the candidate failed, and the old link no longer works. Ask a colleague with full access to make a new link.'))}
${when('healthFollowUp', alert('warn', '2 health answers need follow-up', 'Check them before you approve.'), true)}
<div style="display: flex; flex-wrap: wrap; gap: 20px; align-items: flex-start"><div style="flex: 2 1 500px; min-width: 0; display: flex; flex-direction: column; gap: 20px">${onboarding}${docs}</div>
<div style="flex: 1 1 280px; min-width: 0; display: flex; flex-direction: column; gap: 20px">${card({ title: 'Candidate', body: `<dl style="margin: -8px 0 0">${row('Email', 'ella.hart@example.co.nz')}${row('Job role', 'Warehouse assistant')}${row('Pay rate', `${when('pay', '$26.50 per hour', true)}${when('noPay', noAccess)}`)}${row('Start date', '15 Dec 2026')}</dl>` })}
${card({ title: 'History', body: `<ol style="margin: -10px 0 0; padding: 0; list-style: none">${hist('Submitted by the candidate', '10 Dec 2026, 14:12')}${hist('Pay rate changed', `${when('pay', 'From $25.00 to $26.50 · ', true)}9 Dec 2026, 10:02`)}${hist('Candidate created', '8 Dec 2026, 09:15')}</ol>` })}</div></div>`

// ---------- edit employee ----------
const two = (a, b) => `<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 12px">${a}${b}</div>`
const edit = `${pageHead({ crumbs: [['Employees'], ['Aroha Ngata']], title: 'Edit profile' })}
${when('manageEmployees', card({ title: 'Aroha Ngata', body: `<div style="max-width: 560px; display: flex; flex-direction: column; gap: 14px">${two(input('Full name', 'Aroha Ngata'), input('Email', 'aroha.ngata@example.co.nz'))}${two(input('Position title', 'Forklift operator'), input('Phone (optional)', '021 555 0142'))}
${when('personal', `<div style="display: flex; flex-direction: column; gap: 14px">${input('Date of birth (optional)', '1994-08-21', { type: 'date' })}${input('Address (optional)', '14 Kowhai Street, Otahuhu, Auckland 1062')}</div>`, true)}
${when('noPersonal', `<div style="display: flex; flex-direction: column; gap: 4px; padding: 12px; border: 1px solid ${T.border}; border-radius: ${T.r.control}; background: ${T.subtle}"><span style="font-size: 13px; font-weight: 500">Date of birth and address</span>${withheld}<span style="font-size: 12px; color: ${T.muted}">Saving keeps the stored values.</span></div>`)}
<div>${btn('primary', 'Save changes')}</div></div>` }), true)}
${when('noManageEmployees', alert('info', 'No Edit button for this role', 'On the employee page the buttons Edit profile, Start offboarding, Upload and Assign to site are not shown. (Prototype note)'))}`

// ---------- dashboard ----------
const task = (kind, n, title, detail) => `<div style="display: flex; align-items: center; gap: 12px; padding: 12px 20px; border-top: 1px solid #F1F0EC"><span style="width: 32px; height: 32px; flex: none; border-radius: 8px; border: 1px solid ${T[kind][2]}; background: ${T[kind][1]}; color: ${T[kind][0]}; display: flex; align-items: center; justify-content: center; font-weight: 700">${n}</span><span style="display: flex; flex-direction: column"><span style="font-weight: 600">${title}</span><span style="font-size: 13px; color: ${T.muted}">${detail}</span></span></div>`
const stat = (label, n) => `<div style="padding: 16px 20px; display: flex; flex-direction: column; gap: 4px"><span style="font-size: 12px; color: ${T.muted}">${label}</span><span style="font-size: 28px; line-height: 32px; font-weight: 600">${n}</span></div>`
const dashboard = `${when('owner', alert('warn', 'Payment for CoreSuite is overdue', 'You can keep working as usual. To avoid losing access, please contact your CoreSuite provider.'), true)}
${pageHead({ title: 'Dashboard' })}
${card({ title: 'Workforce', pad: false, body: `<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(160px, 1fr))">${stat('Active', 18)}${stat('Onboarding', 6)}${stat('Offboarding', 1)}${stat('Not assigned to a site', 3)}</div>` })}
${card({ title: 'Onboarding', pad: false, body: `<div style="margin-top: -1px">${task('warn', 3, 'Candidates to review', 'Jack O’Brien, Ella Hart, Kiri Moana')}${task('info', 2, 'Ready to activate', 'Zoe Clarke, Leo Fraser')}</div>` })}
${card({ title: 'Contracts &amp; compliance', pad: false, body: `<div style="margin-top: -1px">${when('personal', task('bad', 1, 'Work visa expired', 'Sam Patel · expired 2 Dec 2026'), true)}${task('warn', 2, 'Contracts awaiting signature', 'Priya Sharma, Daniel Kim')}${when('seeHs', task('warn', 4, 'H&amp;S acknowledgements outstanding', 'Site induction v3 · Aroha Ngata and 3 more'), true)}${when('seeEmails', task('bad', 1, 'Email failed to send', 'Contract to Daniel Kim'), true)}</div>` })}`

// ---------- a page opened by URL ----------
const hsPage = `${when('seeHs', `${pageHead({ title: 'H&amp;S documents', actions: when('manageHs', btn('primary', 'Upload document', { ico: 'plus' }), true) })}${card({ pad: false, body: table([['Title', 50], ['Version', 20], ['Status', 30]], [['Site induction', '3', badge('ok', 'Active')], ['Forklift safety', '1', badge('ok', 'Active')]], 420) })}`, true)}
${when('noHs', `<section style="max-width: 480px; margin: 40px auto; display: flex; flex-direction: column; align-items: flex-start; gap: 12px; padding: 24px; border: 1px solid ${T.border}; border-radius: ${T.r.card}; background: ${T.surface}"><span style="width: 44px; height: 44px; border-radius: 999px; border: 1px solid ${T.neutral[2]}; background: ${T.neutral[1]}; color: ${T.neutral[0]}; display: flex; align-items: center; justify-content: center">${icon(lock, 22, 'currentColor', 2)}</span><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">You do not have access to this page.</h1><p style="margin: 0; color: ${T.text2}">Your role at this company does not include it. Ask an owner if you need it.</p>${btn('secondary', 'Go to the dashboard')}</section>`)}`

const main = `${strip}
${when('onCandidate', `<div style="display: flex; flex-direction: column; gap: 20px">${candidate}</div>`, true)}
${when('onEdit', `<div style="display: flex; flex-direction: column; gap: 20px">${edit}</div>`)}
${when('onDashboard', `<div style="display: flex; flex-direction: column; gap: 20px">${dashboard}</div>`)}
${when('onHs', `<div style="display: flex; flex-direction: column; gap: 20px">${hsPage}</div>`)}`

page({
  file: 'RolesAccess.dc.html', title: 'Roles and permissions', active: 'candidates', main, h: 1500, role: '{{role}}',
  navIf: { hs: 'seeHs', outbox: 'seeEmails', templates: 'seeEmails' },
  state: "{ from: null, role: null, screen: 'Candidate', open: {}, link: '', refused: false }",
  props: { state: { editor: 'enum', options: ['Owner', 'Admin', 'Member', 'Recruiter (custom)', 'Payroll (custom)', 'Role changes while working'], default: 'Owner' } },
  vals: `const rights = {
        'Owner': ['owner', 'personal', 'health', 'pay', 'manageCandidates', 'manageEmployees', 'manageHs', 'seeHs', 'seeEmails'],
        'Admin': ['personal', 'health', 'pay', 'manageCandidates', 'manageEmployees', 'manageHs', 'seeHs', 'seeEmails'],
        'Member': ['seeHs', 'seeEmails'],
        'Recruiter (custom)': ['manageCandidates', 'manageEmployees', 'seeHs', 'seeEmails'],
        'Payroll (custom)': ['personal', 'pay', 'manageEmployees']
      };
      const start = this.props.state ?? 'Owner', changing = start === 'Role changes while working', fresh = s.from !== start;
      const role = fresh || !s.role ? (changing ? 'Admin' : start) : s.role;
      const screen = s.screen, open = fresh ? {} : s.open, link = fresh ? '' : s.link, refused = !fresh && s.refused;
      const has = (right) => rights[role].includes(right);
      const set = (next) => this.setState(Object.assign({ from: start, role, screen, open, link, refused }, next));
      const chip = (name, on, pick) => ({ name, on: on ? 'true' : 'false', pick, line: on ? '${T.accent}' : '${T.borderStrong}', fill: on ? '${T.accentSoft}' : '${T.surface}', ink: on ? '${T.accent}' : '${T.text2}' });
      const reveal = (key, what) => ({ text: open[key] ? 'Hide' : 'Show', label: (open[key] ? 'Hide ' : 'Show ') + what, toggle: () => set({ open: Object.assign({}, open, { [key]: !open[key] }) }) });
      const ready = screen === 'Candidate to activate';
      const full = has('personal') && has('health') && has('pay');
      const missing = [has('personal') ? '' : 'personal, tax and bank details', has('health') ? '' : 'health answers', has('pay') ? '' : 'pay rates'].filter(Boolean).join(', ').replace(/, ([^,]*)$/, ' and $1').replace('personal and tax', 'personal, tax');
      const flags = {};
      for (const right of rights.Owner) flags[right] = has(right);
      return Object.assign(flags, {
        role: role.replace(' (custom)', ''),
        roles: Object.keys(rights).map((name) => chip(name, name === role, () => set({ role: name, open: {}, link: '', refused: false }))),
        screens: ['Candidate', 'Candidate to activate', 'Edit employee', 'Dashboard', 'H&S page by URL'].map((name) => chip(name, name === screen, () => set({ screen: name }))),
        onCandidate: screen === 'Candidate' || ready, inReview: !ready, isReady: ready, onEdit: screen === 'Edit employee', onDashboard: screen === 'Dashboard', onHs: screen === 'H&S page by URL',
        noPersonal: !has('personal'), noHealth: !has('health'), noPay: !has('pay'), noHs: !has('seeHs'), noManageEmployees: !has('manageEmployees'),
        canApprove: full && !ready, approveBlocked: has('manageCandidates') && !full && !ready, missing, healthFollowUp: has('health') && !ready,
        canActivate: ready && has('personal'), activateBlocked: ready && has('manageCandidates') && !has('personal'),
        healthHidden: has('health') && !open.med, healthShown: has('health') && !!open.med,
        id: reveal('id', 'identity details'), work: reveal('work', 'right to work details'), tax: reveal('tax', 'tax and bank details'), med: reveal('med', 'health declarations'),
        dob: open.id ? '2 Apr 1998' : '•• ••• 1998', address: open.id ? '4/18 Great South Road, Ōtāhuhu, Auckland 1062' : '••••, Auckland', visa: open.work ? '30 Jun 2027' : '•• ••• 2027',
        ird: open.tax ? '49-091-850' : '••-•••-850', bank: open.tax ? '12-3456-7890123-00' : '••-••••-•••••23-00',
        linkFull: link === 'made' && full, linkSent: link === 'made' && !full, linkFailed: link === 'failed',
        newLink: () => set({ link: 'made' }), failLink: () => set({ link: 'failed' }), refused,
        tryAction: () => { if (changing && role === 'Admin') set({ role: 'Member', refused: true, link: '', open: {} }); }
      });`,
})
