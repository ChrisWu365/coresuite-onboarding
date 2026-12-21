// Slice 33: the invitation page, server-rendered under /account like sign-in (slice 32). One board: the State tweak starts
// from a situation, the buttons click through. Two-factor set-up and the too-many-attempts page repeat the slice 32 pages
// (AccountSignIn.dc.html), shown here so the new-account flow can be followed to its end.
import { T, alert } from './build.mjs'
import { when, centred, panel, h1, p, f, fe, cb, lk, scan, RULE } from './account-parts.mjs'

const co = 'Harbour Labour Ltd'
const who = (email, role) => `<dl style="margin: 0; display: flex; flex-direction: column; gap: 8px; padding: 12px; border: 1px solid ${T.border}; border-radius: ${T.r.control}; background: ${T.subtle}">${[['Email', email], ['Role', role]].map(([k, v]) => `<div style="display: flex; gap: 12px"><dt style="flex: 0 0 64px; color: ${T.muted}">${k}</dt><dd style="margin: 0; font-weight: 500; overflow-wrap: anywhere">${v}</dd></div>`).join('')}</dl>`
const fixed = (title, text) => panel(`${h1(title)}<div role="alert">${p(text)}</div>`)
const joined = (go) => panel(`${h1(`You joined ${co}`)}<div role="status">${p('Your access is ready.')}</div>${cb('primary', 'Open CoreSuite', go)}`)

const screens = [
  ['newAcc', panel(`${h1(`Join ${co} on CoreSuite`)}${who('dana.lee@example.com', 'Member')}${fe('Choose a password', { type: 'password', auto: 'new-password', hint: RULE }, 'ePw')}${fe('Confirm password', { type: 'password', auto: 'new-password' }, 'eCf')}${cb('primary', 'Create account and join', 'create')}`)],
  ['setup', panel(`${h1('Set up two-factor sign-in')}${p('CoreSuite holds bank, IRD and health details, so every member signs in with a code as well as a password.')}${scan('')}${fe('6-digit code', { code: true, auto: 'one-time-code', ph: '000000' }, 'eNone')}${cb('primary', 'Turn on two-factor sign-in', 'toJoined')}<div style="font-size: 12px; color: ${T.muted}">Same page as AccountSignIn (slice 32); its recovery codes page follows before this one.</div>`)],
  ['out', panel(`${h1(`${co} invited dana.lee@example.com`)}${p('You already have a CoreSuite account for this address. Sign in to accept.')}${cb('primary', 'Sign in to accept', 'toIn')}`)],
  ['in', panel(`${h1(`Join ${co} as Member`)}${p('You are signed in as dana.lee@example.com.')}${cb('primary', 'Accept invitation', 'toJoined')}${cb('secondary', 'Not now', 'toStart')}`)],
  ['signin', panel(`${h1('Sign in to CoreSuite')}${f('Email', { value: 'dana.lee@example.com', type: 'email' })}${f('Password', { type: 'password' })}<div style="font-size: 12px; color: ${T.muted}">The existing sign-in page, with its code step. It returns to the invitation afterwards.</div>${cb('primary', 'Sign in', 'toIn')}`)],
  ['joined', joined('toStart')],
  ['wrong', panel(`${h1('This invitation is for another account')}<div role="alert">${p('You are signed in with a different account. Sign out, then open the link again.')}</div>${cb('primary', 'Sign out', 'toOut')}`)],
  ['unknown', fixed('This invitation link is not valid', 'Check that you opened the whole link from the email.')],
  ['expired', fixed('This invitation has expired', 'Ask the person who invited you to send a new one.')],
  ['revoked', fixed('This invitation was withdrawn', 'The person who invited you cancelled it.')],
  ['used', panel(`${h1('This invitation has already been used')}<div role="alert">${p('Sign in instead.')}</div>${cb('primary', 'Sign in', 'toIn')}`)],
  ['unavail', fixed("This invitation can't be accepted right now", 'Please contact the company that invited you.')],
  ['throttled', panel(`${h1('Too many attempts')}<div role="alert">${p('Too many attempts. Wait a minute and try again.')}</div><div style="font-size: 12px; color: ${T.muted}">Same page as AccountSignIn (slice 32).</div>`)],
]
const main = centred(`<div style="font-size: 12px; color: ${T.muted}; text-align: center">/account/invitation?token=…</div>${screens.map(([k, html]) => when('s_' + k, html)).join('\n')}`)

const MAP = {
  'New account': ['newAcc', ''], 'New account: password too short': ['newAcc', 'short'], 'New account: password too common': ['newAcc', 'common'],
  'New account: passwords differ': ['newAcc', 'match'], 'Two-factor set-up': ['setup', ''], 'You joined': ['joined', ''],
  'Existing account, signed out': ['out', ''], 'Existing account, signed in': ['in', ''], 'Signed in as another email': ['wrong', ''],
  'Link not valid': ['unknown', ''], 'Expired': ['expired', ''], 'Withdrawn': ['revoked', ''], 'Already used': ['used', ''],
  'Company unavailable': ['unavail', ''], 'Too many attempts': ['throttled', ''],
}
import { page } from './build.mjs'
page({
  file: 'AccountInvitation.dc.html', title: 'Invitation', active: '', main: '', outside: main, h: 900,
  state: "{ from: null, step: null, err: '' }",
  props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'New account' } },
  vals: `const MAP = ${JSON.stringify(MAP)};
      const start = this.props.state ?? 'New account';
      const fresh = s.from !== start, m = MAP[start] || MAP['New account'];
      const at = fresh ? m[0] : s.step, err = fresh ? m[1] : s.err;
      const set = (n) => this.setState(Object.assign({ from: start, step: at, err: '' }, n));
      const ep = (name, text) => ({ [name]: !!text, [name + 'No']: !text, [name + 'Text']: text });
      const pw = { short: 'Use at least 8 characters.', common: 'This password is too common' }[err] || '';
      const v = Object.assign({ open: false,
        create: () => set({ step: 'setup' }), toJoined: () => set({ step: 'joined' }), toIn: () => set({ step: at === 'out' || at === 'used' ? 'signin' : 'in' }),
        toStart: () => set({ step: 'newAcc' }), toOut: () => set({ step: 'out' }) },
        ep('ePw', pw), ep('eCf', err === 'match' ? 'The passwords do not match' : ''), ep('eNone', ''));
      for (const k of ${JSON.stringify(screens.map(([k]) => k))}) v['s_' + k] = at === k;
      return v;`,
})
