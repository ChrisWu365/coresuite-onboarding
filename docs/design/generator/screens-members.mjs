// Slice 33: the Members page of the admin app, with its dialogs. One interactive board: the State tweak starts from a
// situation, the dashed strip picks who is signed in, and every button works. The account pages are in screens-invitation.mjs.
import { T, badge, chip, card, alert, empty, pageHead, page } from './build.mjs'
import { when, click, dialogs, strip, blocked } from './members-parts.mjs'

const th = (t, w, right) => `<th scope="col" style="width: ${w}%; padding: 8px 12px; font-size: 12px; font-weight: 500; color: ${T.muted}; background: ${T.subtle}; border-bottom: 1px solid ${T.border}${right ? '; text-align: right' : ''}">${t}</th>`
const td = (inner, right) => `<td style="padding: 10px 12px; color: ${T.text2}; border-bottom: 1px solid #F1F0EC${right ? '; text-align: right; white-space: nowrap' : ''}">${inner}</td>`
const name = (inner) => `<th scope="row" style="padding: 10px 12px; font-weight: 500; color: ${T.text}; border-bottom: 1px solid #F1F0EC; overflow-wrap: anywhere">${inner}</th>`
const grid = (head, row) => `<div style="overflow-x: auto"><table class="t" style="width: 100%; min-width: 720px; font-size: 14px; text-align: left"><thead><tr>${head}</tr></thead><tbody><sc-for list="{{rows}}" as="r" hint-placeholder-count="3"><tr>${row}</tr></sc-for></tbody></table></div>`.replace(/\{\{rows\}\}/, '{{LIST}}')
const acts = (a, b, locked, [x, y]) => `${when(locked, `<span style="font-size: 13px; color: ${T.muted}">Owner only</span>`)}${when(x, click('ghost', a[0], a[1], { size: 'sm' }))}${when(y, click('ghost', b[0], b[1], { size: 'sm' }))}`

const memberRow = `${name(`{{r.email}}${when('r.you', ` ${chip('You')}`)}${when('r.last', ` ${badge('warn', 'Last owner')}`)}`)}${td(chip('{{r.role}}'))}${td('{{r.since}}')}${td(acts(['Change role', 'r.change'], ['Remove', 'r.remove'], 'r.locked', ['r.canChange', 'r.canRemove']), true)}`
const inviteRow = `${name('{{r.email}}')}${td(chip('{{r.role}}'))}${td('{{r.by}}')}${td(`${when('r.expired', badge('bad', 'Expired'))}${when('r.open', '{{r.expires}}')}`)}${td(acts(['Resend', 'r.resend'], ['Revoke', 'r.revoke'], 'r.locked', ['r.canAct', 'r.canAct']), true)}`
const heads = (cols) => cols.map(([t, w, r]) => th(t, w, r)).join('')
const members = card({ title: 'Members', aside: `<span style="font-size: 13px; color: ${T.muted}">{{memberCount}}</span>`, pad: false, body: grid(heads([['Email', 34], ['Role', 14], ['Member since', 18], ['', 34, true]]), memberRow).replace('{{LIST}}', '{{members}}') })
const invites = card({ title: 'Invitations', pad: false, body: `${when('hasInvites', grid(heads([['Email', 28], ['Role', 12], ['Invited by', 26], ['Expires', 14], ['', 20, true]]), inviteRow).replace('{{LIST}}', '{{invites}}'), true)}${when('noInvites', empty('No open invitations', 'People you invite appear here until they accept.'))}` })
const denied = `<section style="max-width: 480px; margin: 40px auto; display: flex; flex-direction: column; gap: 8px; padding: 24px; border: 1px solid ${T.border}; border-radius: ${T.r.card}; background: ${T.surface}"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">You do not have access to this page</h1><p style="margin: 0; color: ${T.text2}">Members is for owners and admins. The page is not in your menu. You can still leave this company from the panel at the bottom left.</p></section>`

const main = `${strip}
${when('canRead', `<div style="display: flex; flex-direction: column; gap: 20px">${pageHead({ title: 'Members', actions: when('canInvite', click('primary', 'Invite member', 'openInvite', { ico: 'plus' }), true) })}
${when('flash', alert('ok', '{{flashTitle}}', '{{flashText}}'))}
${when('stale', alert('bad', 'That invitation changed while you were working', 'It was accepted or revoked, so it can no longer be resent or revoked. The lists below show the current state.'))}
${members}${invites}</div>`, true)}
${when('canNotRead', denied)}
${dialogs}`

const leave = `<div style="padding: 8px 12px 0; border-top: 1px solid ${T.border}">${click('ghost', 'Leave company', 'openLeave', { ico: 'leave' }).replace('display: inline-flex', 'display: flex; width: 100%; justify-content: flex-start')}</div>`
const co = `<div style="padding: 0 12px 8px"><div style="display: flex; align-items: center; height: 36px; box-sizing: border-box; padding: 0 10px; border: 1px solid ${T.border}; border-radius: ${T.r.control}; background: ${T.surface}; font-size: 13px; font-weight: 600">{{co}}</div></div>`

const MAP = {
  'Owner: members and invitations': {}, 'Owner: the only owner (Last owner)': { solo: true }, 'Admin: members and invitations': { role: 'Admin' },
  'Member: no Members page, can leave': { role: 'Member' }, 'No open invitations': { none: true },
  'Invite: editing': { dlg: 'invite' }, 'Invite: saving': { dlg: 'invite', busy: true }, 'Invite: already a member': { dlg: 'invite', err: 'member' },
  'Invite: invitation already open': { dlg: 'invite', err: 'open' }, 'Invite: email could not be sent': { dlg: 'invite', err: 'mail' }, 'Invite: Admin sees no Owner role': { role: 'Admin', dlg: 'invite' },
  'Change role': { dlg: 'change' }, 'Change role: last owner': { dlg: 'change', err: 'last' },
  'Remove member': { dlg: 'remove' }, 'Remove member: last owner': { dlg: 'remove', err: 'last' },
  'Revoke invitation': { dlg: 'revoke', target: 'mia.chen@example.com' }, 'Resend invitation': { dlg: 'resend', target: 'mia.chen@example.com' },
  'Resend: invitation accepted meanwhile': { stale: true, gone: ['mia.chen@example.com'] },
  'Leave company (other companies: opens the next one)': { dlg: 'leave', role: 'Admin' }, 'Leave company (the only company)': { dlg: 'leave', role: 'Admin', only: true }, 'Leave company: last owner': { dlg: 'leave', solo: true, err: 'last' },
  'Access lost (other companies)': { lost: true }, 'No company left': { lost: true, noCo: true },
}
page({
  file: 'Members.dc.html', title: 'Members', active: 'members', main, h: 1100, role: '{{roleLine}}', company: co, outside: blocked,
  navIf: { members: 'canRead' }, extra: { nav: ['Organisation', ['members', 'Members', 'Members.dc.html']], user: leave },
  state: "{ from: null }",
  props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Owner: members and invitations' } },
  vals: `const MAP = ${JSON.stringify(MAP)};
      const start = this.props.state ?? 'Owner: members and invitations';
      const D = { role: 'Owner', solo: false, dlg: '', err: '', busy: false, target: 'sam.rivera@example.com', flash: '', stale: false, lost: false, noCo: false, menu: false, fail: false, gone: [], renewed: [], added: false, roleOver: {}, none: false, only: false, co: 'Harbour Labour Ltd' };
      const cur = s.from !== start ? Object.assign({}, D, MAP[start]) : s;
      const all = ['mia.chen@example.com', 'ravi.shah@example.com', 'alex.kim@example.com'];
      if (cur.none) cur.gone = all;
      const set = (n) => this.setState(Object.assign({}, cur, { from: start, menu: false, flash: '', stale: false }, n));
      const role = cur.solo ? 'Owner' : cur.role, isOwner = role === 'Owner';
      const mem = [['hr.admin@example.co.nz', role, '3 Mar 2026', true], ['sam.rivera@example.com', cur.solo ? 'Admin' : 'Owner', '3 Mar 2026'], ['priya.nair@example.com', 'Admin', '12 May 2026'], ['jo.tane@example.com', 'Member', '2 Sep 2026'], ['kai.wong@example.com', 'Member', '20 Nov 2026']]
        .filter((m) => !cur.gone.includes(m[0])).map((m) => ({ email: m[0], role: cur.roleOver[m[0]] || m[1], since: m[2], you: !!m[3] }));
      const owners = mem.filter((m) => m.role === 'Owner').length;
      const members = mem.map((m) => { const last = m.you && m.role === 'Owner' && owners === 1; const can = !last && (isOwner || m.role !== 'Owner');
        return Object.assign(m, { last, canChange: can, canRemove: can, locked: !last && !can,
          change: () => set({ dlg: 'change', err: '', target: m.email }), remove: () => set({ dlg: 'remove', err: '', target: m.email }) }); });
      const inv = [['mia.chen@example.com', 'Member', 'hr.admin@example.co.nz', '19 Dec 2026', true], ['ravi.shah@example.com', 'Owner', 'sam.rivera@example.com', '23 Dec 2026'], ['alex.kim@example.com', 'Admin', 'hr.admin@example.co.nz', '24 Dec 2026']];
      if (cur.added) inv.push(['dana.lee@example.com', 'Member', 'hr.admin@example.co.nz', '25 Dec 2026']);
      const invites = inv.filter((i) => !cur.gone.includes(i[0])).map((i) => { const expired = !!i[4] && !cur.renewed.includes(i[0]); const can = isOwner || i[1] !== 'Owner';
        return { email: i[0], role: i[1], by: i[2], expired, open: !expired, expires: cur.renewed.includes(i[0]) ? '25 Dec 2026' : i[3], canAct: can, locked: !can,
          resend: () => set({ dlg: 'resend', err: '', target: i[0] }), revoke: () => set({ dlg: 'revoke', err: '', target: i[0] }) }; });
      const ERR = { member: 'Already a member', open: 'An invitation is already open for this email. Resend it instead.', mail: 'The email could not be sent, so no invitation was made. Email may be switched off.', last: 'A company needs at least one owner. Make someone else an owner first.' };
      const dlg = cur.dlg, e = cur.err, onField = dlg === 'invite' && (e === 'member' || e === 'open'), top = dlg && !onField && e ? ERR[e] : '';
      const done = (n, title, text) => set(Object.assign({ dlg: '', err: '', busy: false, flash: title, flashText: text }, n));
      const FL = { invite: ['Invitation sent', 'The email with the link went to the new member. It works for 7 days.'], change: ['Role changed', 'It applies to their next request.'], remove: ['Member removed', 'They can no longer open this company. Their account and other companies are unchanged.'], revoke: ['Invitation revoked', 'The link in the email no longer works.'], resend: ['Invitation resent', 'The earlier link stops working. The new one lasts 7 days.'] };
      const lose = () => set({ lost: true, dlg: '', noCo: false });
      const others = ['Northside Labour', 'Summit Staffing'];
      const opts = (list, on, f) => list.map(([label, v]) => ({ label, on: on === v, line: on === v ? '${T.accent}' : '${T.borderStrong}', fill: on === v ? '${T.accentSoft}' : '${T.surface}', ink: on === v ? '${T.accent}' : '${T.text2}', pick: () => f(v) }));
      return {
        open: !cur.lost, closed: cur.lost, canRead: role !== 'Member', canNotRead: role === 'Member', canInvite: role !== 'Member', roleLine: role, co: cur.co,
        isOwner, notOwner: !isOwner, members, invites, hasInvites: invites.length > 0, noInvites: invites.length === 0, memberCount: members.length + ' members',
        flash: !!cur.flash, flashTitle: cur.flash, flashText: cur.flashText, stale: cur.stale,
        dInvite: dlg === 'invite', dChange: dlg === 'change', dRemove: dlg === 'remove', dRevoke: dlg === 'revoke', dResend: dlg === 'resend', dLeave: dlg === 'leave',
        busy: cur.busy, idle: !cur.busy, eTop: !!top, eTopText: top, eEmail: onField, eEmailNo: !onField, eEmailText: ERR[e],
        close: () => set({ dlg: '', err: '', busy: false }), openInvite: () => set({ dlg: 'invite', err: '' }), openLeave: () => set({ dlg: 'leave', err: '' }),
        send: () => (cur.fail ? set({ err: 'member' }) : done({ added: true, none: false, gone: cur.gone.filter((g) => g !== 'dana.lee@example.com') }, ...FL.invite)),
        act: () => { const last = e === 'last' || cur.fail || (dlg === 'leave' && role === 'Owner' && owners === 1);
          if (dlg === 'leave') return last ? set({ err: 'last' }) : cur.only ? set({ lost: true, noCo: true, dlg: '' })
            : done({ co: others[0], role: 'Member', solo: false }, 'You left ' + cur.co, 'The page loaded again with ' + others[0] + ', another of your companies.');
          if (dlg === 'change') return cur.fail ? set({ err: 'last' }) : done({ roleOver: Object.assign({}, cur.roleOver, { [cur.target]: cur.roleOver[cur.target] === 'Member' ? 'Admin' : 'Member' }) }, ...FL.change);
          if (dlg === 'remove') return cur.fail ? set({ err: 'last' }) : done({ gone: [...cur.gone, cur.target] }, ...FL.remove);
          if (cur.fail) return set({ dlg: '', gone: [...cur.gone, cur.target], stale: true });
          return dlg === 'revoke' ? done({ gone: [...cur.gone, cur.target] }, ...FL.revoke) : done({ renewed: [...cur.renewed, cur.target] }, ...FL.resend); },
        loseAccess: lose, toStart: () => set({ lost: false, noCo: false }),
        lostSwitch: cur.lost && !cur.noCo, lostNote: cur.lost && !cur.noCo, menuState: cur.menu ? 'true' : 'false', menu: cur.menu, others: others.map((n) => ({ name: n, pick: () => set({ lost: false, co: n }) })),
        toggleMenu: () => this.setState(Object.assign({}, cur, { from: start, menu: !cur.menu })),
        lostTitle: cur.noCo ? 'You do not belong to a company yet.' : 'You no longer have access to ' + cur.co,
        lostText: cur.noCo ? 'Ask the person who manages CoreSuite at your company to add you.' : 'An owner or admin removed your access, or you left. Your other companies are unchanged.',
        roleOpts: opts([['Owner', 'Owner'], ['Admin', 'Admin'], ['Member', 'Member']], role, (v) => set({ role: v, solo: false })),
        ownerOpts: opts([['Two or more', false], ['Only me', true]], cur.solo, (v) => set({ solo: v, role: v ? 'Owner' : cur.role })),
        failOpts: opts([['Succeeds', false], ['Fails', true]], cur.fail, (v) => set({ fail: v }))
      };`,
})
