// Slice 42: the platform company page with recovery: invite a replacement owner, the member list with the two-factor
// reset, and the reply-to address. Same shell, header and Summary card as the Platform board (slice 34). One interactive
// board: the State tweak starts from a situation, the dashed strip picks what the next save meets, every button works.
import { card, alert, fieldGrid, pageHead, page, btn } from './build.mjs'
import { when, click } from './members-parts.mjs'
import { badges, shell } from './platform-parts.mjs'
import { dialogs, members, owner, email, strip } from './recovery-parts.mjs'

const summary = card({ title: 'Summary', body: fieldGrid([['Status', badges('c')], ['Last day', 'No end date'], ['Created', '3 Mar 2026'], ['Members', '{{cMembers}}']], 2) })
const head = pageHead({ crumbs: [['Companies', '#'], ['Harbour Crew']], title: 'Harbour Crew', meta: badges('c'),
  actions: `${btn('secondary', 'Rename')}${btn('secondary', 'Change status')}${btn('secondary', 'Change last day')}` })
const body = `${strip}
${when('stale', alert('bad', 'This company was changed by someone else', 'Reload to see the current details.', click('secondary', 'Reload', 'reload')))}
${when('flash', alert('ok', '{{flashTitle}}', '{{flashText}}'))}
${head}
<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(420px, 1fr)); gap: 20px; align-items: start">${summary}${owner}</div>
${members}${email}
${dialogs}`

const R = 'dana.lee@example.com'
const MAP = {
  'Company with owner': {}, 'Replacement: editing': { dlg: 'repl' }, 'Replacement: no reason': { dlg: 'repl', err: 'reason' },
  'Replacement: invalid email': { dlg: 'repl', err: 'invalid' }, 'Replacement: already a member': { dlg: 'repl', err: 'member' },
  'Replacement: invitation already open': { dlg: 'repl', err: 'open' }, 'Replacement: saving': { dlg: 'repl', busy: true },
  'Replacement: email failed': { mail: true }, 'Replacement pending': { pend: true, flash: 'Replacement invitation sent', flashText: 'Its owners were told by email.' },
  'Replacement expired': { pend: true, invExp: true }, 'Replacement: revoke': { pend: true, dlg: 'revoke' },
  'Members: list': {}, 'Members: none': { empty: true }, 'Reset two-factor': { dlg: 'reset', who: 0 }, 'Reset: no reason': { dlg: 'reset', who: 0, err: 'reason' },
  'Reset: saving': { dlg: 'reset', who: 0, busy: true }, 'Reset: done': { reset: [0], flash: 'Two-factor reset', flashText: 'aroha.parata@example.com sets it up again at their next sign-in.' },
  'Reply-to: none': {}, 'Reply-to: set': { reply: 'office@harbourcrew.example.com' }, 'Reply-to: change': { dlg: 'reply' },
  'Reply-to: change existing': { dlg: 'reply', reply: 'office@harbourcrew.example.com' }, 'Reply-to: invalid': { dlg: 'reply', err: 'reply' },
  'Reply-to: saved': { reply: 'office@harbourcrew.example.com', flash: 'Reply-to address saved', flashText: 'Replies to its emails go there.' },
  'Reply-to: cleared': { flash: 'Reply-to address cleared', flashText: 'Replies to its emails are not delivered anywhere.' },
  'Someone else changed it': { stale: true },
}
page({
  file: 'PlatformRecovery.dc.html', title: 'Platform recovery', active: 'dashboard', main: '', h: 1300, role: 'Owner', outside: shell(body),
  state: '{ from: null }',
  props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Company with owner' } },
  vals: `const MAP = ${JSON.stringify(MAP)};
      const start = this.props.state ?? 'Company with owner';
      const D = { dlg: '', err: '', busy: false, flash: '', flashText: '', stale: false, mail: false, next: 'ok', pend: false, invExp: false, empty: false, who: 0, reset: [], reply: '' };
      const cur = s.from !== start ? Object.assign({}, D, MAP[start]) : s;
      const set = (n) => this.setState(Object.assign({}, cur, { from: start, flash: '', stale: false, mail: false }, n));
      const done = (n, title, text) => set(Object.assign({ dlg: '', err: '', busy: false, flash: title, flashText: text }, n));
      const stale = () => cur.next === 'stale' && (set({ dlg: '', err: '', stale: true }), true);
      const mailFails = () => cur.next === 'mail' && (set({ dlg: '', err: '', mail: true }), true);
      const base = [['aroha.parata@example.com', 'Owner', true], ['mere.tipene@example.com', 'Admin', true], ['liam.chen@example.com', 'Member', false], ['ruby.martin@example.com', 'Member', true], ['platform.admin@example.com', 'Admin', true, true]];
      const people = cur.empty ? [] : base;
      const rows = people.map((b, i) => { const on = b[2] && !cur.reset.includes(i); return { email: b[0], role: b[1], you: !!b[3], set: on, notSet: !on, canReset: on && !b[3], reset: () => set({ dlg: 'reset', err: '', who: i }) }; });
      const opts = (list, on, fn) => list.map(([label, v]) => ({ label, on: on === v, line: on === v ? '${'#4338CA'}' : '${'#D4D1CA'}', fill: on === v ? '${'#EEF2FF'}' : '${'#FFFFFF'}', ink: on === v ? '${'#4338CA'}' : '${'#4A5361'}', pick: () => fn(v) }));
      const emailErr = { invalid: 'Enter a valid email address', member: 'This person is already a member', open: 'An owner invitation is already open' }[cur.err];
      return { cActive: true, cTrial: false, cDue: false, cSusp: false, cExp: false, closed: true, open: false, member: true, home: 'Harbour Crew', toShell: () => {}, close: () => set({ dlg: '', err: '', busy: false }),
        cMembers: people.length, memberCount: people.length + ' members', rows, hasRows: rows.length > 0, noRows: rows.length === 0,
        stale: cur.stale, flash: !!cur.flash, flashTitle: cur.flash, flashText: cur.flashText, mailErr: cur.mail,
        ownHas: !cur.empty, ownNone: cur.empty, pend: cur.pend, invEmail: '${R}', invOpen: !cur.invExp, invExpired: cur.invExp,
        dRepl: cur.dlg === 'repl', dRevoke: cur.dlg === 'revoke', dReset: cur.dlg === 'reset', dReply: cur.dlg === 'reply', busy: cur.busy, idle: !cur.busy,
        eEmail: !!emailErr, eEmailNo: !emailErr, emailErr: emailErr || '', eReason: cur.err === 'reason', eReasonNo: cur.err !== 'reason',
        eReplyBad: cur.err === 'reply', eReplyBadNo: cur.err !== 'reply', hasReply: !!cur.reply, hasReplyNo: !cur.reply, replyValue: cur.reply,
        rEmail: (base[cur.who] || base[0])[0],
        openRepl: () => set({ dlg: 'repl', err: '' }), openRevoke: () => set({ dlg: 'revoke' }), openReply: () => set({ dlg: 'reply', err: '' }),
        sendRepl: () => mailFails() || stale() || done({ pend: true, invExp: false }, 'Replacement invitation sent', 'Its owners were told by email.'),
        resend: () => mailFails() || stale() || done({ invExp: false }, 'Invitation resent', 'The earlier link stops working. The new one lasts 7 days.'),
        revoke: () => stale() || done({ pend: false }, 'Invitation revoked', 'The link in the email no longer works.'),
        doReset: () => stale() || done({ reset: cur.reset.concat([cur.who]) }, 'Two-factor reset', (base[cur.who] || base[0])[0] + ' sets it up again at their next sign-in.'),
        saveReply: () => stale() || done({ reply: 'office@harbourcrew.example.com' }, 'Reply-to address saved', 'Replies to its emails go there.'),
        clearReply: () => stale() || done({ reply: '' }, 'Reply-to address cleared', 'Replies to its emails are not delivered anywhere.'),
        reload: () => set({ dlg: '' }),
        nextOpts: opts([['Works', 'ok'], ['Email fails', 'mail'], ['Someone else changed it', 'stale']], cur.next, (v) => set({ next: v }))
      };`,
})
