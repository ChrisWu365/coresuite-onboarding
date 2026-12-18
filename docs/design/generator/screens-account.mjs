// Slice 32: sign-in pages. One interactive board: pick a situation with the State tweak, then click through the steps.
// Two switches under the card steer the click-through: whether the member already has two-factor, and whether the next attempt fails.
import { T, alert, page } from './build.mjs'
import { when, centred, panel, h1, p, step, f, fe, errBox, cb, lk, scan, codeGrid, stored, RULE } from './account-parts.mjs'

const link = (text, hole) => `<div style="text-align: center">${lk(text, hole)}</div>`
const email = f('Email', { value: 'alex@harbourcrew.example', type: 'email', auto: 'username' })
const trust = `<label style="display: flex; gap: 10px; cursor: pointer"><input type="checkbox" style="width: 18px; height: 18px; margin: 1px 0 0; accent-color: ${T.accent}">Trust this browser for 30 days</label>`

const screens = [
  ['signin', panel(`${h1('Sign in to CoreSuite')}${errBox('eLogin')}${email}${f('Password', { type: 'password', auto: 'current-password' })}<div style="text-align: right">${lk('Forgot password?', 'toForgot')}</div>${cb('primary', 'Sign in', 'signIn')}`)],
  ['code', panel(`${h1('Enter your code')}${p('Open your authenticator app and enter the 6-digit code for CoreSuite.')}${errBox('eCode')}${f('6-digit code', { code: true, auto: 'one-time-code', ph: '000000' })}${trust}${cb('primary', 'Verify', 'verify')}${link('Use a recovery code instead', 'useRecov')}`)],
  ['recov', panel(`${h1('Use a recovery code')}${p('Enter one of the recovery codes you stored when you set up two-factor sign-in. Each works once.')}${errBox('eCode')}${f('Recovery code', { ph: 'xxxx-xxxx', auto: 'off' })}${trust}${cb('primary', 'Verify', 'verify')}${link('Use my authenticator app instead', 'useApp')}`)],
  ['left', panel(`${h1('You are signed in')}${alert('warn', 'You have 7 recovery codes left', 'Make new recovery codes before you run out. The old ones stop working when you do.', '<a href="AccountSecurity.dc.html" style="font-weight: 500">Make new recovery codes</a>')}${cb('primary', 'Continue to CoreSuite', 'goApp')}`)],
  ['setup', panel(`${h1('Set up two-factor sign-in')}${p('CoreSuite holds bank, IRD and health details, so every member signs in with a code as well as a password.')}${scan('')}${step(2, 'Enter the 6-digit code')}${fe('6-digit code', { code: true, auto: 'one-time-code', ph: '000000' }, 'eCode')}${cb('primary', 'Turn on two-factor sign-in', 'turnOn')}`)],
  ['codes', panel(`${h1('Your recovery codes')}${p('If you lose your phone, a recovery code lets you sign in.')}${alert('warn', 'Store these somewhere safe.', 'Each works once, and you will not see them again.')}${codeGrid()}${stored('goApp', 'Continue to CoreSuite')}`)],
  ['forgot', panel(`${h1('Forgot your password?')}${p('Enter your email address and we will send you a link to choose a new one.')}${email}${cb('primary', 'Send reset link', 'sendLink')}${link('Back to sign in', 'toSignin')}`)],
  ['sent', panel(`${h1('Check your email')}<div role="status">${p('If an account exists for this address, we have sent a link. It works for one hour.')}</div>${link('Back to sign in', 'toSignin')}<div style="padding-top: 12px; border-top: 1px dashed ${T.borderStrong}; font-size: 12px; color: ${T.muted}">Prototype: ${lk('open the link in the email', 'openLink')}</div>`)],
  ['reset', panel(`${h1('Choose a new password')}${fe('New password', { type: 'password', auto: 'new-password', hint: RULE }, 'ePw')}${fe('Confirm new password', { type: 'password', auto: 'new-password' }, 'eCf')}${cb('primary', 'Change password', 'changePw')}`)],
  ['done', panel(`${h1('Password changed')}<div role="status">${p('Your password has been changed. Sign in with your new password.')}</div>${cb('primary', 'Sign in', 'toSignin')}`)],
  ['invalid', panel(`${h1('This link is no longer valid')}${p('It may have been used, have expired, or have been replaced by a newer link.')}${cb('primary', 'Send a new link', 'toForgot')}`)],
  ['throttled', panel(`${h1('Too many attempts')}<div role="alert">${p('Too many attempts. Wait a minute and try again.')}</div>${link('Back to sign in', 'toSignin')}`)],
  ['app', panel(`${h1('Welcome to CoreSuite')}${p('This is where the dashboard opens.')}${link('Start again from sign in', 'toSignin')}`)],
]

const toggle = (label, hole) => `<span>${label}: <button type="button" onClick="{{${hole}}}" style="padding: 0; border: none; background: transparent; font: inherit; font-weight: 600; color: ${T.accent}; cursor: pointer; text-decoration: underline">{{${hole}Label}}</button></span>`
const strip = `<div style="display: flex; flex-wrap: wrap; gap: 4px 20px; justify-content: center; font-size: 12px; color: ${T.muted}">Prototype controls ${toggle('Member already has two-factor', 'toggleHas')}${toggle('Next attempt fails', 'toggleFail')}</div>`
const main = centred(`${screens.map(([k, html]) => when('s_' + k, html)).join('\n')}${strip}`)

const MAP = {
  'Sign in': ['signin', ''], 'Sign in: wrong email or password': ['signin', 'login'], 'Two-factor code': ['code', ''],
  'Two-factor code: wrong code': ['code', 'code'], 'Recovery code': ['recov', ''], 'Recovery code used': ['left', ''],
  'Forced set-up': ['setup', ''], 'Set-up: wrong code': ['setup', 'code'], 'Recovery codes shown once': ['codes', ''],
  'Forgot password': ['forgot', ''], 'Reset link sent': ['sent', ''], 'Reset password': ['reset', ''],
  'Reset: too short': ['reset', 'short'], 'Reset: too common': ['reset', 'common'], 'Reset: your email address': ['reset', 'email'],
  'Reset: passwords differ': ['reset', 'match'], 'Password changed': ['done', ''], 'Link no longer valid': ['invalid', ''], 'Too many attempts': ['throttled', ''],
}
page({
  file: 'AccountSignIn.dc.html', title: 'Sign in and two-factor', active: '', main: '', outside: main, h: 980,
  state: "{ from: null, step: null, err: '', stored: false, has: true, fail: false }",
  props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Sign in' } },
  vals: `const MAP = ${JSON.stringify(MAP)};
      const start = this.props.state ?? 'Sign in';
      const fresh = s.from !== start;
      const m = MAP[start] || MAP['Sign in'];
      const at = fresh ? m[0] : s.step, err = fresh ? m[1] : s.err;
      const stored = !fresh && s.stored, has = fresh ? true : s.has, fail = !fresh && s.fail;
      const set = (n) => this.setState(Object.assign({ from: start, step: at, err: '', stored, has, fail }, n));
      const ep = (name, text) => ({ [name]: !!text, [name + 'No']: !text, [name + 'Text']: text });
      const wrong = 'That code did not work. Check your authenticator app and try again.';
      const pw = { short: 'Use at least 8 characters.', common: 'This password is too common', email: 'Your password cannot be your email address' }[err] || '';
      const v = Object.assign({ open: false, stored, storedNo: !stored, toggleStored: () => set({ stored: !stored }),
        toggleHasLabel: has ? 'Yes' : 'No', toggleFailLabel: fail ? 'Yes' : 'No',
        toggleHas: () => set({ has: !has }), toggleFail: () => set({ fail: !fail }),
        toForgot: () => set({ step: 'forgot' }), toSignin: () => set({ step: 'signin' }), sendLink: () => set({ step: 'sent' }), openLink: () => set({ step: 'reset' }),
        signIn: () => (fail ? set({ err: 'login' }) : set({ step: has ? 'code' : 'setup' })),
        useRecov: () => set({ step: 'recov' }), useApp: () => set({ step: 'code' }),
        verify: () => (fail ? set({ err: 'code' }) : set({ step: at === 'recov' ? 'left' : 'app' })),
        turnOn: () => (fail ? set({ err: 'code' }) : set({ step: 'codes' })),
        goApp: () => set({ step: 'app' }),
        changePw: () => (fail ? set({ err: 'common' }) : set({ step: 'done' }))
      }, ep('eLogin', err === 'login' ? 'Invalid email or password.' : ''), ep('eCode', err === 'code' ? wrong : ''),
        ep('ePw', pw), ep('eCf', err === 'match' ? 'The passwords do not match' : ''));
      for (const k of ${JSON.stringify(screens.map(([k]) => k))}) v['s_' + k] = at === k;
      return v;`,
})
