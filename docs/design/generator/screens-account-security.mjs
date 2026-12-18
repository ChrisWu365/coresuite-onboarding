// Slice 32: the signed-in account page (reached from the sidebar user panel). A centred page with a way back, because
// the shared app shell has no user-panel menu to hang the link on; the panel's link is described in the slice design.
import { T, badge, card, alert, h2, page } from './build.mjs'
import { when, centred, panel, h1, p, f, fe, errBox, cb, lk, scan, codeGrid, stored, RULE } from './account-parts.mjs'

const confirm = (title, intro, go) => panel(`${h2(title)}${p(intro)}${errBox('eConf')}${f('Current password', { type: 'password', auto: 'current-password' })}${f('Code from your app, or a recovery code', { auto: 'one-time-code', hint: 'Use a code from the app on your current phone, or one of your recovery codes.' })}<div style="display: flex; gap: 8px">${cb('primary', 'Continue', go, false)}${cb('secondary', 'Cancel', 'toOver', false)}</div>`)
const views = [
  ['over', `${card({ title: 'Password', body: `${p('Changing your password signs you out everywhere else.')}<div style="margin-top: 12px">${cb('secondary', 'Change password', 'toPw', false)}</div>` })}
${card({ title: 'Two-factor sign-in', aside: badge('ok', 'On'), body: `${p('Required for every member. It cannot be switched off.')}<dl style="margin: 12px 0; display: flex; gap: 12px; padding: 8px 0; border-top: 1px solid #F1F0EC"><dt style="flex: 0 0 140px; color: ${T.muted}">Recovery codes</dt><dd style="margin: 0; font-weight: 500">7 left</dd></dl><div style="display: flex; flex-wrap: wrap; gap: 8px">${cb('secondary', 'Move to a new phone', 'toMove', false)}${cb('secondary', 'Make new recovery codes', 'toCodes', false)}</div>` })}`],
  ['pw', panel(`${h2('Change password')}${fe('Current password', { type: 'password', auto: 'current-password' }, 'eCur')}${fe('New password', { type: 'password', auto: 'new-password', hint: RULE }, 'ePw')}${fe('Confirm new password', { type: 'password', auto: 'new-password' }, 'eCf')}<div style="display: flex; gap: 8px">${cb('primary', 'Change password', 'savePw', false)}${cb('secondary', 'Cancel', 'toOver', false)}</div>`)],
  ['pwDone', panel(`${alert('ok', 'Password changed', 'You were signed out everywhere else.')}${cb('secondary', 'Back to account security', 'toOver', false)}`)],
  ['moveC', confirm('Move to a new phone', 'First confirm it is you, with the current password and a code from the app you use now.', 'moveNext')],
  ['moveS', panel(`${h2('Move to a new phone')}${p('Your current phone keeps working until you finish.')}${scan('new phone')}<div style="font-weight: 600">2 Enter the 6-digit code from the new app</div>${fe('6-digit code', { code: true, auto: 'one-time-code', ph: '000000' }, 'eCode')}<div style="display: flex; gap: 8px">${cb('primary', 'Move two-factor sign-in', 'moveSave', false)}${cb('secondary', 'Cancel', 'toOver', false)}</div>`)],
  ['moveDone', panel(`${alert('ok', 'Two-factor sign-in moved to your new phone', 'You were signed out everywhere else, and we emailed you.')}${cb('secondary', 'Back to account security', 'toOver', false)}`)],
  ['codesC', confirm('Make new recovery codes', 'First confirm it is you, with the current password and a code from your app.', 'codesNext')],
  ['codesShown', panel(`${h2('Your new recovery codes')}${alert('warn', 'Store these somewhere safe.', 'Each works once, and you will not see them again. Your old recovery codes no longer work.')}${codeGrid()}${stored('toOver', 'Done')}`)],
]
const main = centred(`<a href="Dashboard.dc.html" style="font-weight: 500">&larr; Back to CoreSuite</a>${h1('Account security')}${p('Signed in as alex@harbourcrew.example', true)}${views.map(([k, html]) => when('v_' + k, html)).join('\n')}`, 560)

const MAP = {
  'Account security': ['over', ''], 'Change password': ['pw', ''], 'Change password: wrong current password': ['pw', 'wrong'],
  'Change password: new password refused': ['pw', 'common'], 'Change password: passwords differ': ['pw', 'match'], 'Password changed': ['pwDone', ''],
  'Move to a new phone: confirm': ['moveC', ''], 'Move to a new phone: wrong password or code': ['moveC', 'conf'], 'Move to a new phone: scan': ['moveS', ''],
  'Move to a new phone: wrong code': ['moveS', 'code'], 'Moved to a new phone': ['moveDone', ''], 'New recovery codes: confirm': ['codesC', ''],
  'New recovery codes: wrong password or code': ['codesC', 'conf'], 'New recovery codes shown': ['codesShown', ''],
}
page({
  file: 'AccountSecurity.dc.html', title: 'Account security', active: '', main: '', outside: main, h: 1100,
  state: "{ from: null, view: null, err: '', stored: false, fail: false }",
  props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Account security' } },
  vals: `const MAP = ${JSON.stringify(MAP)};
      const start = this.props.state ?? 'Account security';
      const fresh = s.from !== start;
      const m = MAP[start] || MAP['Account security'];
      const at = fresh ? m[0] : s.view, err = fresh ? m[1] : s.err, stored = !fresh && s.stored;
      const set = (n) => this.setState(Object.assign({ from: start, view: at, err: '', stored }, n));
      const ep = (name, text) => ({ [name]: !!text, [name + 'No']: !text, [name + 'Text']: text });
      const v = Object.assign({ open: false, stored, storedNo: !stored, toggleStored: () => set({ stored: !stored }),
        toOver: () => set({ view: 'over' }), toPw: () => set({ view: 'pw' }), toMove: () => set({ view: 'moveC' }), toCodes: () => set({ view: 'codesC' }),
        savePw: () => set({ view: 'pwDone' }), moveNext: () => set({ view: 'moveS' }), moveSave: () => set({ view: 'moveDone' }), codesNext: () => set({ view: 'codesShown' })
      }, ep('eCur', err === 'wrong' ? 'Your current password is not correct' : ''), ep('ePw', err === 'common' ? 'This password is too common' : ''),
        ep('eCf', err === 'match' ? 'The passwords do not match' : ''),
        ep('eConf', err === 'conf' ? 'That password or code did not work. Try again.' : ''),
        ep('eCode', err === 'code' ? 'That code did not work. Check your authenticator app and try again.' : ''));
      for (const k of ${JSON.stringify(views.map(([k]) => k))}) v['v_' + k] = at === k;
      return v;`,
})
