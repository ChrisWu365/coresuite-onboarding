// Slice 34: the platform pages, where the operator of CoreSuite creates and manages companies. One interactive board:
// the State tweak starts from a situation, the dashed strip picks what the next save meets, and every button works.
// The platform pages have their own shell; in the company shell a platform administrator sees one extra item, Platform.
import { T, I, badge, card, alert, fieldGrid, input, pageHead, page } from './build.mjs'
import { when, click } from './members-parts.mjs'
import { badges, shell, newSheet, dialogs, strip } from './platform-parts.mjs'

// The sidebar draws the icon named by the item key; the platform item has its own.
I.platform ??= '<path d="m12 3 9 5-9 5-9-5z"></path><path d="m3 13 9 5 9-5"></path><path d="m3 17 9 5 9-5"></path>'

const th = (t, w) => `<th scope="col" style="width: ${w}%; padding: 8px 12px; font-size: 12px; font-weight: 500; color: ${T.muted}; background: ${T.subtle}; border-bottom: 1px solid ${T.border}">${t}</th>`
const td = (inner) => `<td style="padding: 10px 12px; color: ${T.text2}; border-bottom: 1px solid #F1F0EC">${inner}</td>`
const nameBtn = `<button type="button" onClick="{{r.open}}" style="padding: 0; border: none; background: none; font: inherit; font-weight: 500; color: ${T.text}; text-align: left; cursor: pointer; overflow-wrap: anywhere">{{r.name}}</button>`
const row = `<th scope="row" style="padding: 10px 12px; border-bottom: 1px solid #F1F0EC">${nameBtn}</th>${td(badges('r.'))}${td('{{r.last}}')}${td('{{r.created}}')}${td('{{r.members}}')}`
// Nothing about the people a company employs: the list shows its active members only (AC-34.9).
const list = card({ pad: false, body: `<div style="overflow-x: auto"><table class="t" style="width: 100%; min-width: 720px; font-size: 14px; text-align: left"><thead><tr>${th('Name', 30)}${th('Status', 22)}${th('Last day', 18)}${th('Created', 18)}${th('Members', 12)}</tr></thead><tbody><sc-for list="{{rows}}" as="r" hint-placeholder-count="5"><tr>${row}</tr></sc-for></tbody></table></div>` })

const owner = card({ title: 'Owner', body: `<div style="display: flex; flex-direction: column; align-items: flex-start; gap: 12px">
${when('mailErr', `<div style="width: 100%">${alert('bad', 'The invitation email could not be sent', 'Nothing was saved; try again.')}</div>`)}
${when('ownPending', `<div style="width: 100%; display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; padding: 10px 12px; border: 1px solid ${T.border}; border-radius: ${T.r.control}"><div style="flex: 1 1 220px; min-width: 0"><div style="font-weight: 500; color: ${T.text}; overflow-wrap: anywhere">{{invEmail}}</div><div style="font-size: 13px; color: ${T.muted}">${when('invOpen', 'Invitation expires {{invExpires}}', true)}${when('invExpired', badge('bad', 'Expired'))}</div></div>${when('invActs', `${click('ghost', 'Resend', 'resend', { size: 'sm' })}${click('ghost', 'Revoke', 'openRevoke', { size: 'sm' })}`, true)}</div>`)}
${when('ownNone', `<p style="margin: 0; color: ${T.text2}">The owner sets up the company's members. You can invite only the first owner; after that, its owners invite people.</p><div style="width: 100%; max-width: 420px">${input('Owner email', 'mere.tipene@example.com', { type: 'email', hint: 'They get an email with a link that works for 7 days.' })}</div>${click('primary', 'Send invitation', 'sendInvite')}`, true)}
${when('ownBlocked', `<p style="margin: 0; color: ${T.text2}">{{blockedText}}</p>`)}
${when('ownHas', `<p style="margin: 0; color: ${T.text2}">This company has an owner. Its owners invite and manage members.</p>`)}</div>` })
const summary = card({ title: 'Summary', body: fieldGrid([['Status', badges('c')], ['Last day', '{{cLast}}'], ['Created', '{{cCreated}}'], ['Members', '{{cMembers}}']], 2) })

const crumbs = pageHead({ crumbs: [['Companies', '#'], ['{{cName}}']], title: '{{cName}}', meta: badges('c'),
  actions: `${click('secondary', 'Rename', 'openRename')}${click('secondary', 'Change status', 'openStatus')}${click('secondary', 'Change last day', 'openExpiry')}` }).replace('href="#"', 'href="#" onClick="{{toList}}"')
const body = `${strip}
${when('stale', alert('bad', 'This company was changed by someone else', 'Reload to see the current details.', click('secondary', 'Reload', 'reload')))}
${when('flash', alert('ok', '{{flashTitle}}', '{{flashText}}'))}
${when('vList', `${pageHead({ title: 'Companies', meta: `<span style="font-size: 13px; color: ${T.muted}">{{count}}</span>`, actions: click('primary', 'New company', 'openNew', { ico: 'plus' }) })}${list}`, true)}
${when('vCo', `${crumbs}<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(420px, 1fr)); gap: 20px; align-items: start">${summary}${owner}</div>`)}
${newSheet}${dialogs}`

// The company shell: the extra navigation item, or the refusal for a user without the platform right (AC-34.3).
const main = `${when('showNav', `${pageHead({ title: 'Dashboard' })}${alert('info', 'Prototype note', 'A platform administrator sees one extra item, Platform, at the bottom of the navigation. It opens the platform pages in their own shell, which also works with no company or a suspended one.', click('secondary', 'Open Platform', 'toPlatform'))}`, true)}
${when('denied', `<section style="max-width: 480px; margin: 40px auto; display: flex; flex-direction: column; gap: 8px; padding: 24px; border: 1px solid ${T.border}; border-radius: ${T.r.card}; background: ${T.surface}"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">You do not have access to this page</h1><p style="margin: 0; color: ${T.text2}">The platform pages are for the operator of CoreSuite. They are not in your menu.</p></section>`)}`

const MAP = {
  'Companies list': {}, 'New company: editing': { dlg: 'new' }, 'New company: name in use': { dlg: 'new', err: 'name' },
  'New company: last day before today': { dlg: 'new', err: 'date' }, 'New company: saving': { dlg: 'new', busy: true },
  'Company created: invite its owner': { view: 'co', at: 5, added: true, flash: 'Company created', flashText: 'Invite its owner to get started.' },
  'Owner: invitation pending': { view: 'co', at: 3 }, 'Owner: invitation expired': { view: 'co', at: 3, invExp: true },
  'Owner: invitation email failed': { view: 'co', at: 5, added: true, mail: true }, 'Owner: revoke invitation': { view: 'co', at: 3, dlg: 'revoke' },
  'Owner: company has an owner': { view: 'co', at: 0 }, 'Owner: company expired': { view: 'co', at: 4 }, 'Suspended company': { view: 'co', at: 2 },
  'Rename': { view: 'co', at: 3, dlg: 'rename' }, 'Rename: name in use': { view: 'co', at: 3, dlg: 'rename', err: 'name' },
  'Change status: from Trial': { view: 'co', at: 3, dlg: 'status' }, 'Change status: from Active': { view: 'co', at: 0, dlg: 'status' },
  'Change status: from Past due': { view: 'co', at: 1, dlg: 'status' }, 'Change status: from Suspended': { view: 'co', at: 2, dlg: 'status' },
  'Change status: no reason for suspending': { view: 'co', at: 0, dlg: 'status', target: 'Suspended', err: 'reason' },
  'Change last day': { view: 'co', at: 3, dlg: 'expiry' }, 'Change last day: before today': { view: 'co', at: 3, dlg: 'expiry', err: 'date' },
  'Someone else changed it': { view: 'co', at: 1, stale: true }, 'Administrator with no company': { member: false },
  'Company menu: the Platform item': { view: 'shell' }, 'Access refused (no platform right)': { view: 'denied' },
}
page({
  file: 'Platform.dc.html', title: 'Platform administration', active: 'dashboard', main, h: 1000, role: 'Owner', outside: shell(body),
  navIf: { platform: 'showNav' }, extra: { nav: ['Organisation', ['platform', 'Platform', 'Platform.dc.html']] },
  state: '{ from: null }',
  props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Companies list' } },
  vals: `const MAP = ${JSON.stringify(MAP)};
      const start = this.props.state ?? 'Companies list';
      const D = { view: 'list', at: 0, dlg: '', err: '', busy: false, flash: '', flashText: '', stale: false, next: 'ok', member: true, added: false, invExp: false, mail: false, target: '', noEnd: false, ov: {} };
      const cur = s.from !== start ? Object.assign({}, D, MAP[start]) : s;
      const set = (n) => this.setState(Object.assign({}, cur, { from: start, flash: '', stale: false, mail: false }, n));
      const today = '2026-12-22', M = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
      const fmt = (d) => d ? Number(d.slice(8)) + ' ' + M[Number(d.slice(5, 7)) - 1] + ' ' + d.slice(0, 4) : 'No end date';
      const base = [['Harbour Crew', 'Active', '', '3 Mar 2026', 5, 'has'], ['Northside Labour', 'PastDue', '2027-01-31', '14 Jul 2026', 3, 'has'],
        ['Summit Staffing', 'Suspended', '', '2 Sep 2026', 2, 'has'], ['Kauri Crew', 'Trial', '2027-03-15', '18 Dec 2026', 0, 'pending'], ['Coastal Hire', 'Trial', '2026-12-15', '1 Nov 2026', 0, 'none']];
      if (cur.added) base.push(['Totara Staffing', 'Trial', '2027-03-31', '22 Dec 2026', 0, 'none']);
      const cos = base.map((b, i) => Object.assign({ name: b[0], status: b[1], exp: b[2], created: b[3], members: b[4], owner: b[5], inv: 'aroha.parata@example.com' }, cur.ov[i] || {}));
      const flags = (c) => ({ Trial: c.status === 'Trial', Active: c.status === 'Active', Due: c.status === 'PastDue', Susp: c.status === 'Suspended', Exp: !!c.exp && c.exp < today });
      const rows = cos.map((c, i) => Object.assign(flags(c), { name: c.name, last: fmt(c.exp), created: c.created, members: c.members, open: () => set({ view: 'co', at: i, dlg: '', invExp: false }) }));
      const c = cos[cur.at] || cos[0], f = flags(c), blocked = f.Susp || f.Exp;
      const done = (n, title, text, more) => set({ dlg: '', err: '', busy: false, invExp: more ? false : cur.invExp, ov: Object.assign({}, cur.ov, { [cur.at]: Object.assign({}, cur.ov[cur.at] || {}, n) }), flash: title, flashText: text });
      const stale = () => cur.next === 'stale' && (set({ dlg: '', err: '', stale: true }), true);
      const LABEL = { Trial: 'Trial', Active: 'Active', PastDue: 'Past due', Suspended: 'Suspended' };
      const ALLOWED = { Trial: ['Active', 'Suspended'], Active: ['PastDue', 'Suspended'], PastDue: ['Active', 'Suspended'], Suspended: ['Active'] };
      const NOTE = { Suspended: 'Members and portal links are blocked; emails wait.', PastDue: 'Members keep working and see a payment warning.',
        Active: c.status === 'Suspended' ? 'Access is restored; nothing was changed.' : c.status === 'Trial' ? 'The trial ends; members keep working as before.' : 'The payment warning goes away.' };
      const ACT = { Suspended: 'Suspend company', Active: 'Activate company', PastDue: 'Mark as past due' };
      const DONE = { Suspended: ' is suspended. Its members and portal links are blocked from their next request.', Active: ' is active. Its data is unchanged.', PastDue: ' is marked as past due. Its members see a payment warning.' };
      const allowed = ALLOWED[c.status], target = allowed.includes(cur.target) ? cur.target : allowed[0];
      const opts = (list, on, fn) => list.map(([label, v]) => ({ label, on: on === v, line: on === v ? '${T.accent}' : '${T.borderStrong}', fill: on === v ? '${T.accentSoft}' : '${T.surface}', ink: on === v ? '${T.accent}' : '${T.text2}', pick: () => fn(v) }));
      const mailFails = () => cur.next === 'mail' && (set({ mail: true }), true);
      return Object.assign({ cTrial: f.Trial, cActive: f.Active, cDue: f.Due, cSusp: f.Susp, cExp: f.Exp }, {
        open: cur.view === 'shell' || cur.view === 'denied', closed: cur.view === 'list' || cur.view === 'co', showNav: cur.view === 'shell', denied: cur.view === 'denied',
        member: cur.member, home: 'Harbour Crew', vList: cur.view === 'list', vCo: cur.view === 'co', rows, count: rows.length + ' companies',
        stale: cur.stale, flash: !!cur.flash, flashTitle: cur.flash, flashText: cur.flashText, mailErr: cur.mail,
        cName: c.name, cStatusLabel: LABEL[c.status], cLast: fmt(c.exp), cCreated: c.created, cMembers: c.members, newName: c.name + ' Ltd',
        ownHas: c.owner === 'has', ownPending: c.owner === 'pending', ownNone: c.owner === 'none' && !blocked, ownBlocked: c.owner !== 'has' && blocked,
        blockedText: f.Susp ? 'Reactivate the company before inviting its owner.' : 'Its last day has passed. Change the last day before inviting its owner.',
        invEmail: c.inv, invExpired: cur.invExp, invOpen: !cur.invExp, invExpires: c.invExpires || '25 Dec 2026', invActs: !blocked,
        dNew: cur.dlg === 'new', dRename: cur.dlg === 'rename', dStatus: cur.dlg === 'status', dExpiry: cur.dlg === 'expiry', dRevoke: cur.dlg === 'revoke',
        busy: cur.busy, idle: !cur.busy, eName: cur.err === 'name', eNameNo: cur.err !== 'name', eDate: cur.err === 'date', eDateNo: cur.err !== 'date',
        eRename: cur.err === 'name', eRenameNo: cur.err !== 'name', eExp: cur.err === 'date', eExpNo: cur.err !== 'date', eReason: cur.err === 'reason', eReasonNo: cur.err !== 'reason',
        targets: allowed.map((t) => ({ label: LABEL[t], note: NOTE[t], checked: t === target ? 'true' : 'false', line: t === target ? '${T.accent}' : '${T.borderStrong}',
          fill: t === target ? '${T.accentSoft}' : '${T.surface}', ring: t === target ? '5px solid ${T.accent}' : '1px solid ${T.borderStrong}', pick: () => set({ target: t, err: '' }) })),
        needReason: target === 'Suspended', noteOnly: target !== 'Suspended', actDanger: target === 'Suspended', actPrimary: target !== 'Suspended', actLabel: ACT[target],
        hasEnd: !cur.noEnd, noEnd: cur.noEnd, expValue: c.exp && c.exp >= today ? c.exp : '2027-03-31',
        close: () => set({ dlg: '', err: '', busy: false }), openNew: () => set({ dlg: 'new', err: '' }), toList: () => set({ view: 'list', dlg: '' }),
        create: () => set({ added: true, view: 'co', at: 5, dlg: '', err: '', flash: 'Company created', flashText: 'Invite its owner to get started.' }),
        openRename: () => set({ dlg: 'rename', err: '' }), openStatus: () => set({ dlg: 'status', err: '', target: '' }), openExpiry: () => set({ dlg: 'expiry', err: '', noEnd: !c.exp }),
        openRevoke: () => set({ dlg: 'revoke', err: '' }), toggleNoEnd: () => set({ noEnd: !cur.noEnd, err: '' }),
        rename: () => stale() || done({ name: c.name + ' Ltd' }, 'Company renamed', 'Its members see the new name from their next page.'),
        applyStatus: () => stale() || done({ status: target }, 'Status changed', c.name + DONE[target]),
        saveExpiry: () => stale() || done({ exp: cur.noEnd ? '' : (c.exp && c.exp >= today ? c.exp : '2027-03-31') }, 'Last day changed', 'It applies at once.'),
        sendInvite: () => mailFails() || stale() || done({ owner: 'pending', inv: 'mere.tipene@example.com', invExpires: '29 Dec 2026' }, 'Invitation sent', 'The email with the link went to the owner. It works for 7 days.'),
        resend: () => mailFails() || stale() || done({ invExpires: '29 Dec 2026' }, 'Invitation resent', 'The earlier link stops working. The new one lasts 7 days.', true),
        revoke: () => stale() || done({ owner: 'none' }, 'Invitation revoked', 'The link in the email no longer works. You can invite the owner again.'),
        reload: () => set({ dlg: '' }), toShell: () => set({ view: 'shell', dlg: '' }), toPlatform: () => set({ view: 'list' }),
        nextOpts: opts([['Works', 'ok'], ['Email fails', 'mail'], ['Someone else changed it', 'stale']], cur.next, (v) => set({ next: v })),
        memberOpts: opts([['Yes', true], ['No', false]], cur.member, (v) => set({ member: v }))
      });`,
})
