// Slice 41: who viewed sensitive details. One interactive board: the dashed strip (prototype only) picks the role and the screen;
// the State tweak starts from a situation. Full values arrive only after "Show" (AC-41.1, AC-41.2); every "Show", form opening,
// download and returned personal link adds an entry to the owner's list (AC-41.8 to AC-41.10, AC-41.15).
import { T, icon, badge, btn, card, row, table, alert, avatar, pageHead, page, input, fieldGrid, empty } from './build.mjs'

const when = (hole, html, placeholder = false) => `<sc-if value="{{${hole}}}" hint-placeholder-val="{{ ${placeholder} }}">${html}</sc-if>`
const click = (kind, text, hole, opts) => btn(kind, text, opts).replace('type="button"', `type="button" onClick="{{${hole}}}"`)
const eye = '<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z"></path><circle cx="12" cy="12" r="3"></circle>'
const spin = '<path d="M21 12a9 9 0 1 1-6.2-8.6"></path>'

// ---------- prototype strip ----------
const pick = (list) => `<div style="display: flex; flex-wrap: wrap; gap: 4px"><sc-for list="{{${list}}}" as="o" hint-placeholder-count="4"><button type="button" aria-pressed="{{o.on}}" onClick="{{o.pick}}" style="height: 28px; padding: 0 10px; border: 1px solid {{o.line}}; border-radius: ${T.r.pill}; background: {{o.fill}}; color: {{o.ink}}; font: inherit; font-size: 12px; font-weight: 500; cursor: pointer">{{o.name}}</button></sc-for></div>`
const strip = `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; padding: 8px 12px; border: 1px dashed ${T.borderStrong}; border-radius: ${T.r.card}; font-size: 12px; color: ${T.muted}"><span style="font-weight: 600">Prototype only</span><span>Role</span>${pick('roles')}<span>Screen</span>${pick('screens')}<span>The list shows 4 entries at a time here, 20 in the app.</span></div>`

// ---------- one hidden card: Show / loading / shown / failed ----------
// `k` is the card's hole: {{k.label}}, {{k.text}}, {{k.toggle}}, {{k.loading}}, {{k.failed}}, {{k.shown}}, {{k.hidden}}.
const show = (k) => `<button class="btn-ghost" type="button" onClick="{{${k}.toggle}}" aria-label="{{${k}.label}}" style="display: inline-flex; align-items: center; gap: 6px; height: 28px; padding: 0 8px; border: none; border-radius: ${T.r.control}; background: transparent; font: inherit; font-size: 13px; font-weight: 500; color: ${T.text2}; cursor: pointer">${icon(eye, 15)}{{${k}.text}}</button>`
const failed = (k) => when(`${k}.failed`, `<div role="alert" style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px; font-size: 13px; color: ${T.bad[0]}">The details could not be loaded.${click('ghost', 'Try again', `${k}.toggle`, { size: 'sm' })}</div>`)
const loading = (k) => when(`${k}.loading`, `<span role="status" style="display: inline-flex; align-items: center; gap: 6px; font-size: 13px; color: ${T.muted}">${icon(spin, 14)}Loading the details…</span>`)
const group = (title, k, body) => `<section style="display: flex; flex-direction: column; gap: 12px; padding: 16px 20px; border-top: 1px solid #F1F0EC"><div style="display: flex; align-items: center; gap: 8px; min-height: 28px"><h3 style="margin: 0; font-size: 13px; font-weight: 600; color: ${T.text2}">${title}</h3><span style="margin-left: auto; display: flex; align-items: center; gap: 8px">${loading(k)}${show(k)}</span></div>${body}${failed(k)}</section>`

// ---------- the log (AC-41.15 to AC-41.17) ----------
const logRows = `<sc-for list="{{entries}}" as="e" hint-placeholder-count="4"><tr><th scope="row" style="padding: 10px 12px 10px 20px; font-weight: 500; color: ${T.text}; border-bottom: 1px solid #F1F0EC">{{e.who}}</th><td style="padding: 10px 12px; color: ${T.text2}; border-bottom: 1px solid #F1F0EC"><span style="display: flex; flex-wrap: wrap; align-items: center; gap: 6px">{{e.what}}<sc-if value="{{e.asCandidate}}" hint-placeholder-val="{{ false }}"><span style="display: inline-flex; height: 20px; align-items: center; padding: 0 6px; border-radius: ${T.r.control}; background: #F1F0EC; font-size: 12px">as candidate</span></sc-if><sc-if value="{{e.fresh}}" hint-placeholder-val="{{ false }}">${badge('info', 'New', false)}</sc-if></span><span style="display: block; font-size: 12px; color: ${T.muted}">{{e.groups}}</span></td><td style="padding: 10px 20px 10px 12px; color: ${T.text2}; border-bottom: 1px solid #F1F0EC; white-space: nowrap">{{e.when}}</td></tr></sc-for>`
const logTable = `<div style="overflow-x: auto"><table class="t" style="width: 100%; min-width: 520px; font-size: 14px; text-align: left"><thead><tr>${[['Who', 38], ['What was shown', 40], ['When', 22]].map(([n, w], i) => `<th scope="col" style="width: ${w}%; padding: 8px ${i === 2 ? 20 : 12}px 8px ${i === 0 ? 20 : 12}px; font-size: 12px; font-weight: 500; color: ${T.muted}; background: ${T.subtle}; border-bottom: 1px solid ${T.border}">${n}</th>`).join('')}</tr></thead><tbody>${logRows}</tbody></table></div>`
const log = when('owner', card({
  title: 'Who viewed sensitive details', aside: `<span style="font-size: 13px; color: ${T.muted}">Visible to owners only</span>`, pad: false, body: `
${when('logLoading', `<div role="status" style="display: flex; align-items: center; gap: 8px; padding: 20px; color: ${T.muted}">${icon(spin, 16)}Loading…</div>`)}
${when('logFailed', `<div style="padding: 16px 20px">${alert('bad', 'The list could not be loaded.', 'Nothing was lost; the entries are kept.', click('secondary', 'Retry', 'retryLog', { size: 'sm' }))}</div>`)}
${when('logEmpty', empty('No views yet', 'Nobody has viewed these details since this log began.'))}
${when('logRows', logTable, true)}
${when('hasMore', `<div style="padding: 12px 20px; border-top: 1px solid #F1F0EC">${click('secondary', 'Show more', 'more', { size: 'sm' })}</div>`)}` }), true)

// ---------- candidate ----------
const stripe = (text) => `<li style="padding: 10px 12px; border: 1px solid ${T.warn[2]}; border-radius: 8px; background: ${T.warn[1]}">${text}</li>`
const onboarding = card({ title: 'Onboarding details', aside: `<span style="font-size: 13px; color: ${T.muted}">Submitted 10 Dec 2026, 14:12</span>`, pad: false, body: `<div style="margin-top: -1px">
${group('Identity', 'id', `${fieldGrid([['Legal name', 'Ella Rose Hart'], ['Mobile phone', '021 555 0177'], ['Emergency contact', 'Sam Hart · Brother'], ['Date of birth', '{{id.v.dob}}'], ['Address', '{{id.v.address}}']])}`)}
${group('Right to work', 'work', fieldGrid([['Status', 'Work visa'], ['Visa expiry date', '{{work.v.visa}}']]))}
${group('Tax and bank', 'tax', fieldGrid([['IRD number', '{{tax.v.ird}}'], ['Tax code', '{{tax.v.code}}'], ['KiwiSaver', '{{tax.v.kiwi}}'], ['Bank account', '{{tax.v.bank}}']]))}
${group('Health declarations', 'med', `${when('med.hidden', '<span>Completed · 2 answers need follow-up</span>', true)}${when('med.shown', `<ul style="margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 8px">${stripe('<b>Allergies:</b> Yes. Mild hay fever, managed with antihistamines.')}${stripe('<b>Manual lifting:</b> No. Back injury in 2025; can lift up to 10 kg.')}</ul>`)}`)}
${group('Signature', 'sig', fieldGrid([['Signed', '12 Dec 2026 09:41 NZDT'], ['IP address', '{{sig.v.ip}}'], ['Browser', '{{sig.v.ua}}']]))}
</div>` })
const download = (what) => `<a href="#" onClick="{{dl.${what}}}" style="font-weight: 500">Download</a>`
const docs = card({ title: 'Documents', pad: false, body: table([['Type', 30], ['File', 40], ['Size', 14], ['', 16, 'right']], [
  ['Right to work proof', 'visa-grant-letter.pdf', '412 KB', download('proof')],
  ['Employment agreement', 'agreement-ella-hart.pdf', '96 KB', download('agreement')],
], 480) })
const hist = (t, m) => `<li style="display: flex; flex-direction: column; gap: 2px; padding: 10px 0; border-top: 1px solid #F1F0EC"><span style="font-weight: 500">${t}</span><span style="font-size: 13px; color: ${T.muted}">${m}</span></li>`
const payRow = `<span style="display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px">{{pay.v.rate}}${loading('pay')}${show('pay')}</span>${failed('pay')}`
const candidate = `<nav aria-label="Breadcrumb" style="font-size: 13px; color: ${T.muted}">Candidates / Ella Hart</nav>
<section style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; padding: 20px; display: flex; flex-wrap: wrap; align-items: center; gap: 16px">${avatar('EH', 52)}
<div style="flex: 1 1 260px; min-width: 0; display: flex; flex-direction: column; gap: 4px"><div style="display: flex; flex-wrap: wrap; align-items: center; gap: 10px"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Ella Hart</h1>${badge('warn', 'Pending review')}</div><div style="color: ${T.text2}">Warehouse assistant · starts 15 Dec 2026</div></div>
<div style="display: flex; flex-wrap: wrap; gap: 8px">${btn('danger', 'Reject')}${btn('secondary', 'Request changes')}${click('primary', 'Approve & Generate Contract', 'openApprove')}</div></section>
${alert('warn', '2 health answers need follow-up', 'Check them before you approve.')}
<div style="display: flex; flex-wrap: wrap; gap: 20px; align-items: flex-start"><div style="flex: 2 1 500px; min-width: 0; display: flex; flex-direction: column; gap: 20px">${onboarding}${docs}${log}</div>
<div style="flex: 1 1 280px; min-width: 0; display: flex; flex-direction: column; gap: 20px">${card({ title: 'Candidate', body: `<dl style="margin: -8px 0 0">${row('Email', 'ella.hart@example.co.nz')}${row('Job role', 'Warehouse assistant')}${row('Pay rate', payRow)}${row('Start date', '15 Dec 2026')}</dl>` })}
${card({ title: 'History', body: `<ol style="margin: -10px 0 0; padding: 0; list-style: none">${hist('Submitted by the candidate', '10 Dec 2026, 14:12')}${hist('Pay rate changed.', '9 Dec 2026, 10:02')}${hist('Candidate created', '8 Dec 2026, 09:15')}</ol>` })}</div></div>`

// ---------- approve (AC-41.4, AC-41.10) ----------
const approve = `<section role="dialog" aria-labelledby="approve-title" style="max-width: 520px; width: 100%; margin: 0 auto; box-sizing: border-box; display: flex; flex-direction: column; gap: 16px; padding: 24px; border: 1px solid ${T.border}; border-radius: ${T.r.card}; background: ${T.surface}; box-shadow: 0 12px 32px rgba(28, 36, 51, 0.16)">
${when('approveForm', `<h2 id="approve-title" style="margin: 0; font-size: 18px; font-weight: 600">Approve and generate contract</h2><p style="margin: 0; color: ${T.text2}">Check the pay rate. The agreement states it, and the candidate gets a new link to sign.</p>
${loading('pay')}${failed('pay')}${when('pay.shown', input('Pay rate (NZD per hour)', '26.50'), true)}
<div style="display: flex; justify-content: flex-end; gap: 8px">${click('secondary', 'Cancel', 'closeApprove')}${when('approveBlocked', btn('primary', 'Approve').replace('type="button"', 'type="button" disabled'))}${when('approveOpen', click('primary', 'Approve', 'confirmApprove'), true)}</div>`, true)}
${when('approveDone', `<h2 id="approve-title" style="margin: 0; font-size: 18px; font-weight: 600">Agreement generated</h2><p style="margin: 0; color: ${T.text2}">The new link was sent to Ella Hart. You can also copy it now; it is shown once.</p><span style="display: flex; gap: 8px"><input aria-label="Submission link" readonly value="https://hr.example.co.nz/apply/…" style="flex: 1; height: 36px; box-sizing: border-box; padding: 0 10px; border: 1px solid ${T.borderStrong}; border-radius: ${T.r.control}; font: inherit">${btn('secondary', 'Copy link')}</span><div style="display: flex; justify-content: flex-end">${click('primary', 'Done', 'closeApprove')}</div>`)}
</section>
${log}`

// ---------- employee ----------
const employee = `${pageHead({ crumbs: [['Employees'], ['Aroha Ngata']], title: 'Aroha Ngata', meta: badge('ok', 'Active'), actions: click('secondary', 'Edit profile', 'openEdit') })}
<div style="display: flex; flex-wrap: wrap; gap: 20px; align-items: flex-start"><div style="flex: 2 1 500px; min-width: 0; display: flex; flex-direction: column; gap: 20px">
${card({ title: 'Payroll', pad: false, body: `<div style="margin-top: -1px">${group('Tax and bank', 'tax', fieldGrid([['IRD number', '{{tax.v.ird}}'], ['Tax code', '{{tax.v.code}}'], ['KiwiSaver', '{{tax.v.kiwi}}'], ['Bank account', '{{tax.v.bank}}']]))}</div>` })}
${log}</div>
<div style="flex: 1 1 280px; min-width: 0">${card({ title: 'Personal details', pad: false, body: `<div style="margin-top: -1px">${group('Date of birth and address', 'id', `<dl style="margin: 0">${row('Date of birth', '{{id.v.dob}}')}${row('Address', '{{id.v.address}}')}</dl>`)}</div>` })}</div></div>`

// ---------- edit employee (AC-41.4) ----------
const two = (a, b) => `<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 12px">${a}${b}</div>`
const edit = `${pageHead({ crumbs: [['Employees'], ['Aroha Ngata']], title: 'Edit profile' })}
${card({ title: 'Aroha Ngata', body: `<div style="max-width: 560px; display: flex; flex-direction: column; gap: 14px">${two(input('Full name', 'Aroha Ngata'), input('Email', 'aroha.ngata@example.co.nz'))}
${loading('id')}
${when('id.failed', alert('bad', 'Date of birth and address could not be loaded.', 'Saving is off until they load, so the stored values are never erased.', click('secondary', 'Try again', 'id.toggle', { size: 'sm' })))}
${when('id.shown', `<div style="display: flex; flex-direction: column; gap: 14px">${input('Date of birth (optional)', '1994-08-21', { type: 'date' })}${input('Address (optional)', '14 Kowhai Street, Otahuhu, Auckland 1062')}</div>`, true)}
<div>${when('saveBlocked', btn('primary', 'Save changes').replace('type="button"', 'type="button" disabled'))}${when('saveOpen', click('primary', 'Save changes', 'closeEdit'), true)}</div></div>` })}`

// ---------- dashboard (AC-41.7) ----------
const task = (kind, n, title, detail) => `<div style="display: flex; align-items: center; gap: 12px; padding: 12px 20px; border-top: 1px solid #F1F0EC"><span style="width: 32px; height: 32px; flex: none; border-radius: 8px; border: 1px solid ${T[kind][2]}; background: ${T[kind][1]}; color: ${T[kind][0]}; display: flex; align-items: center; justify-content: center; font-weight: 700">${n}</span><span style="display: flex; flex-direction: column"><span style="font-weight: 600">${title}</span><span style="font-size: 13px; color: ${T.muted}">${detail}</span></span></div>`
const dashboard = `${pageHead({ title: 'Dashboard' })}
${card({ title: 'Contracts &amp; compliance', pad: false, body: `<div style="margin-top: -1px">${task('bad', 1, 'Work visa expired', 'Sam Patel')}${task('warn', 2, 'Contracts awaiting signature', 'Priya Sharma, Daniel Kim')}</div>` })}
${alert('info', 'The visa task no longer states the expiry date', 'The date is one click away on the employee’s page, behind Show, where viewing it is logged. (Prototype note)')}`

const main = `${strip}
${when('onCandidate', `<div style="display: flex; flex-direction: column; gap: 20px">${candidate}</div>`, true)}
${when('onApprove', `<div style="display: flex; flex-direction: column; gap: 20px">${approve}</div>`)}
${when('onEmployee', `<div style="display: flex; flex-direction: column; gap: 20px">${employee}</div>`)}
${when('onEdit', `<div style="display: flex; flex-direction: column; gap: 20px">${edit}</div>`)}
${when('onDashboard', `<div style="display: flex; flex-direction: column; gap: 20px">${dashboard}</div>`)}`

// Card key -> what the entry says, its groups, the masked and the full values.
const cards = {
  id: ['Identity details', 'Personal', { dob: ['•• ••• 1998', '2 Apr 1998'], address: ['•••, Auckland', '4/18 Great South Road, Ōtāhuhu, Auckland 1062'] }],
  work: ['Right to work details', 'Personal', { visa: ['•• ••• 2027', '30 Jun 2027'] }],
  tax: ['Tax and bank details', 'Personal', { ird: ['••-•••-850', '49-091-850'], code: ['•••', 'M'], kiwi: ['•••', 'Enrolled · 3%'], bank: ['••-••••-•••••23-00', '12-3456-7890123-00'] }],
  med: ['Health declarations', 'Health', {}],
  pay: ['Pay rate', 'Pay', { rate: ['$••.•• per hour', '$26.50 per hour'] }],
  sig: ['Signature details', 'Personal', { ip: ['203.0.•••.•••', '203.0.113.42'], ua: ['Mozilla/5.0 •••', 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X)'] }],
}

page({
  file: 'SensitiveViews.dc.html', title: 'Who viewed sensitive details', active: 'candidates', main, h: 1900, role: '{{roleLine}}',
  state: "{ from: null }",
  props: { state: { editor: 'enum', options: ['Works', 'Show fails', 'Log empty', 'Log fails to load'], default: 'Works' } },
  methods: `  cur() {
    const start = this.props.state ?? 'Works';
    const base = { from: start, role: 'Owner', screen: 'Candidate', cards: {}, added: [], pages: 1, log: start === 'Log fails to load' ? 'failed' : 'ok', approve: 'form' };
    return this.state.from === start ? Object.assign(base, this.state) : base;
  }
  put(next) { this.setState(Object.assign(this.cur(), next)); }
  // One setState per change: the next state is built from the current one, so nothing depends on when an update lands.
  entry(s, what, groups) { return [{ who: 'hr.admin@example.co.nz', what, groups, when: 'Just now', asCandidate: false, fresh: true }].concat(s.added); }
  record(what, groups, next) { const s = this.cur(); this.put(Object.assign({ added: this.entry(s, what, groups) }, next || {})); }
  reveal(key, note, base) {
    const s = base || this.cur(), card = ${JSON.stringify(cards)}[key];
    if (s.cards[key] === 'shown' && !note) { this.put(Object.assign({}, s, { cards: Object.assign({}, s.cards, { [key]: undefined }) })); return; }
    this.put(Object.assign({}, s, { cards: Object.assign({}, s.cards, { [key]: 'loading' }) }));
    setTimeout(() => {
      const now = this.cur(), ok = now.from !== 'Show fails', cardsNow = Object.assign({}, now.cards, { [key]: ok ? 'shown' : 'failed' });
      this.put(ok ? { cards: cardsNow, added: this.entry(now, card[0] + (note ? ' · ' + note : ''), card[1]) } : { cards: cardsNow });
    }, 700);
  }`,
  vals: `const c = this.cur(), cards = ${JSON.stringify(cards)};
      const chip = (name, on, pick) => ({ name, on: on ? 'true' : 'false', pick, line: on ? '${T.accent}' : '${T.borderStrong}', fill: on ? '${T.accentSoft}' : '${T.surface}', ink: on ? '${T.accent}' : '${T.text2}' });
      const fresh = { cards: {}, added: [], pages: 1, approve: 'form' };
      const holes = {};
      for (const key of Object.keys(cards)) {
        const st = c.cards[key], v = {};
        for (const [name, pair] of Object.entries(cards[key][2])) v[name] = st === 'shown' ? pair[1] : pair[0];
        holes[key] = { v, shown: st === 'shown', hidden: st !== 'shown', loading: st === 'loading', failed: st === 'failed',
          text: st === 'shown' ? 'Hide' : 'Show', label: (st === 'shown' ? 'Hide ' : 'Show ') + cards[key][0].toLowerCase(), toggle: () => this.reveal(key) };
      }
      const candidateLog = [
        ['priya.sharma@example.co.nz', 'Health declarations', 'Health', '17 Dec 2026, 16:05'],
        ['hr.admin@example.co.nz', 'Tax and bank details', 'Personal', '17 Dec 2026, 11:20'],
        ['hr.admin@example.co.nz', 'Employment agreement (file)', 'Personal, Pay', '16 Dec 2026, 15:48'],
        ['priya.sharma@example.co.nz', 'Pay rate', 'Pay', '12 Dec 2026, 10:02'],
        ['tom.wilson@example.co.nz', 'Identity details', 'Personal', '11 Dec 2026, 13:30'],
        ['hr.admin@example.co.nz', 'Personal link', 'Personal, Health, Pay', '8 Dec 2026, 09:15']
      ].map(([who, what, groups, when]) => ({ who, what, groups, when, asCandidate: false, fresh: false }));
      const employeeLog = [
        ['hr.admin@example.co.nz', 'Tax and bank details', 'Personal', '15 Dec 2026, 09:10', false],
        ['priya.sharma@example.co.nz', 'Date of birth and address · Edit profile', 'Personal', '3 Dec 2026, 14:22', false],
        ['hr.admin@example.co.nz', 'Right to work proof (file)', 'Personal', '20 Nov 2026, 11:05', true],
        ['tom.wilson@example.co.nz', 'Health declarations', 'Health', '18 Nov 2026, 16:40', true],
        ['hr.admin@example.co.nz', 'Personal link', 'Personal, Health, Pay', '12 Nov 2026, 08:55', true]
      ].map(([who, what, groups, when, asCandidate]) => ({ who, what, groups, when, asCandidate, fresh: false }));
      const onEmployeeSide = c.screen === 'Employee' || c.screen === 'Edit employee';
      const base = c.from === 'Log empty' ? [] : onEmployeeSide ? employeeLog : candidateLog;
      const all = c.added.concat(base), shown = all.slice(0, c.pages * 4);
      // Opening a form that shows a stored value asks the server for it, and that is logged too (AC-41.4).
      const go = (screen) => {
        const next = Object.assign({}, c, { screen }, fresh);
        if (screen === 'Approve') this.reveal('pay', 'Approve', next);
        else if (screen === 'Edit employee') this.reveal('id', 'Edit profile', next);
        else this.put(next);
      };
      return Object.assign(holes, {
        owner: c.role === 'Owner', roleLine: c.role,
        roles: ['Owner', 'Admin'].map((name) => chip(name, name === c.role, () => this.put({ role: name }))),
        screens: ['Candidate', 'Approve', 'Employee', 'Edit employee', 'Dashboard'].map((name) => chip(name, name === c.screen, () => go(name))),
        onCandidate: c.screen === 'Candidate', onApprove: c.screen === 'Approve', onEmployee: c.screen === 'Employee', onEdit: c.screen === 'Edit employee', onDashboard: c.screen === 'Dashboard',
        entries: shown, hasMore: c.log === 'ok' && all.length > shown.length,
        logLoading: c.log === 'loading', logFailed: c.log === 'failed', logEmpty: c.log === 'ok' && all.length === 0, logRows: c.log === 'ok' && all.length > 0,
        more: () => this.put({ pages: c.pages + 1 }),
        retryLog: () => { this.put({ log: 'loading' }); setTimeout(() => this.put({ log: 'ok' }), 700); },
        dl: { proof: () => this.record('Right to work proof (file)', 'Personal'), agreement: () => this.record('Employment agreement (file)', 'Personal, Pay') },
        openApprove: () => go('Approve'), openEdit: () => go('Edit employee'),
        closeApprove: () => go('Candidate'), closeEdit: () => go('Employee'),
        approveForm: c.approve === 'form', approveDone: c.approve === 'done', approveBlocked: c.cards.pay !== 'shown', approveOpen: c.cards.pay === 'shown',
        confirmApprove: () => this.record('Personal link', 'Personal, Health, Pay', { approve: 'done' }),
        saveBlocked: c.cards.id !== 'shown', saveOpen: c.cards.id === 'shown'
      });`,
})
