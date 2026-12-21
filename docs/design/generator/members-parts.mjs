// Slice 33: markup parts of the Members board: the dialogs (invite, change role, remove, revoke, resend, leave), the
// prototype strip and the two pages that replace the shell (access lost, no company left). Logic lives in screens-members.mjs.
import { T, icon, btn, input, select, alert } from './build.mjs'

export const when = (hole, html, placeholder = false) => `<sc-if value="{{${hole}}}" hint-placeholder-val="{{ ${placeholder} }}">${html}</sc-if>`
export const click = (kind, text, hole, opts) => btn(kind, text, opts).replace('type="button"', `type="button" onClick="{{${hole}}}"`)
const off = (html) => html.replace('<button', '<button disabled aria-disabled="true"').replace('cursor: pointer', 'cursor: not-allowed; opacity: 0.5')
const dangerBox = (hole) => when(hole, `<div role="alert" style="padding: 10px 12px; border: 1px solid ${T.bad[2]}; border-radius: ${T.r.control}; background: ${T.bad[1]}; color: ${T.bad[0]}; font-size: 13px; font-weight: 500">{{${hole}Text}}</div>`)
const text = (t) => `<p style="margin: 0; color: ${T.text2}">${t}</p>`
const emailField = (value) => when('eEmail', input('Email', value, { type: 'email', error: '{{eEmailText}}' })) + when('eEmailNo', input('Email', value, { type: 'email' }))
// The invite starts with no role chosen (no default picked by role name, slice 33 audit S6); change role starts on the current one.
const roles = (label, hint, first = []) => when('isOwner', select(label, [...first, 'Member', 'Admin', 'Owner'], { hint }), true) + when('notOwner', select(label, [...first, 'Member', 'Admin'], { hint: 'Only an owner can give the Owner role.' }))

// One dialog: idle shows Cancel and the action, saving shows both disabled and a status line.
const dialog = (hole, id, title, body, kind, action, go, busy) => when(hole, `<div style="position: fixed; inset: 0; z-index: 20; background: rgba(28, 36, 51, 0.32); display: flex; align-items: center; justify-content: center">
<div role="alertdialog" aria-modal="true" aria-labelledby="${id}" style="width: 460px; max-width: calc(100% - 32px); box-sizing: border-box; background: ${T.surface}; border-radius: 12px; box-shadow: 0 16px 40px rgba(28, 36, 51, 0.18); padding: 24px; display: flex; flex-direction: column; gap: 16px">
<h2 id="${id}" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">${title}</h2>${body}
${when('busy', `<p role="status" style="margin: 0; font-size: 13px; color: ${T.muted}">${busy}</p>`)}
<div style="display: flex; justify-content: flex-end; gap: 8px">${when('idle', `${click('secondary', 'Cancel', 'close')}${click(kind, action, go)}`, true)}${when('busy', `${off(btn('secondary', 'Cancel'))}${off(btn(kind, action))}`)}</div></div></div>`)

export const dialogs = [
  dialog('dInvite', 'dlg-invite', 'Invite member', `${text('They get an email with a link that works for 7 days. The link is never shown here.')}${dangerBox('eTop')}${emailField('dana.lee@example.com')}${roles('Role', undefined, ['Choose a role'])}`, 'primary', 'Send invitation', 'send', 'Sending the invitation...'),
  dialog('dChange', 'dlg-change', 'Change role', `${text('{{target}} gets the new role from their next request.')}${dangerBox('eTop')}${roles('Role')}`, 'primary', 'Save', 'act', 'Saving...'),
  dialog('dRemove', 'dlg-remove', 'Remove member', `${text('Remove {{target}} from {{co}}? They can no longer open this company. Their account and other companies are unchanged.')}${dangerBox('eTop')}`, 'danger', 'Remove member', 'act', 'Removing...'),
  dialog('dRevoke', 'dlg-revoke', 'Revoke invitation', `${text('Revoke the invitation for {{target}}? The link in their email stops working.')}`, 'danger', 'Revoke invitation', 'act', 'Revoking...'),
  dialog('dResend', 'dlg-resend', 'Resend invitation', `${text('Send {{target}} a new email with a new link, valid for 7 days. The earlier link stops working.')}${dangerBox('eTop')}`, 'primary', 'Resend invitation', 'act', 'Sending the invitation...'),
  dialog('dLeave', 'dlg-leave', 'Leave {{co}}?', `${text('You will no longer be able to open it. Your account and other companies are unchanged.')}${dangerBox('eTop')}`, 'danger', 'Leave company', 'act', 'Leaving...'),
].join('\n')

const pick = (list) => `<div style="display: flex; flex-wrap: wrap; gap: 4px"><sc-for list="{{${list}}}" as="o" hint-placeholder-count="3"><button type="button" aria-pressed="{{o.on}}" onClick="{{o.pick}}" style="height: 28px; padding: 0 10px; border: 1px solid {{o.line}}; border-radius: ${T.r.pill}; background: {{o.fill}}; color: {{o.ink}}; font: inherit; font-size: 12px; font-weight: 500; cursor: pointer">{{o.label}}</button></sc-for></div>`
export const strip = `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; padding: 8px 12px; border: 1px dashed ${T.borderStrong}; border-radius: ${T.r.card}; font-size: 12px; color: ${T.muted}"><span style="font-weight: 600">Prototype only</span><span>Signed in as</span>${pick('roleOpts')}<span>Owners</span>${pick('ownerOpts')}<span>Next attempt</span>${pick('failOpts')}${click('secondary', 'Lose access', 'loseAccess', { size: 'sm' })}</div>`

// The page that replaces the shell. Access lost keeps the company switcher and Sign out in the header (AC-33.23).
const menu = when('menu', `<div role="menu" aria-label="Companies" style="position: absolute; z-index: 5; top: 44px; right: 0; width: 240px; box-sizing: border-box; padding: 4px; border: 1px solid ${T.border}; border-radius: ${T.r.card}; background: ${T.surface}; box-shadow: 0 8px 24px rgba(28, 36, 51, 0.12)"><sc-for list="{{others}}" as="c" hint-placeholder-count="2"><button class="btn-ghost" type="button" role="menuitem" onClick="{{c.pick}}" style="display: flex; width: 100%; min-height: 36px; align-items: center; padding: 6px 8px; border: none; border-radius: ${T.r.control}; background: transparent; font: inherit; font-size: 14px; text-align: left; color: ${T.text}; cursor: pointer">{{c.name}}</button></sc-for></div>`)
const switcher = when('lostSwitch', `<div style="position: relative; width: 220px"><button class="btn-secondary" type="button" aria-haspopup="menu" aria-expanded="{{menuState}}" onClick="{{toggleMenu}}" style="display: flex; align-items: center; gap: 8px; width: 100%; height: 36px; box-sizing: border-box; padding: 0 10px; border: 1px solid ${T.border}; border-radius: ${T.r.control}; background: ${T.surface}; font: inherit; font-size: 13px; font-weight: 600; color: ${T.text}; cursor: pointer"><span style="flex: 1; text-align: left">Switch company</span><span style="display: flex; color: ${T.muted}">${icon('<path d="m8 9 4-4 4 4"></path><path d="m8 15 4 4 4-4"></path>', 14)}</span></button>${menu}</div>`)
export const blocked = when('closed', `<div style="min-height: 100vh; font-family: Inter, system-ui, sans-serif; font-size: 14px; line-height: 20px; color: ${T.text}; background: ${T.bg}">
<header style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 10px; min-height: 60px; box-sizing: border-box; padding: 8px 20px; border-bottom: 1px solid ${T.border}"><span aria-hidden="true" style="width: 28px; height: 28px; border-radius: 7px; background: ${T.accent}; color: #FFFFFF; display: flex; align-items: center; justify-content: center; font-weight: 700; font-size: 13px">C</span><span style="font-weight: 600; font-size: 15px">CoreSuite</span>
<div style="margin-left: auto; display: flex; flex-wrap: wrap; align-items: center; gap: 8px">${switcher}${click('ghost', 'Sign out', 'toStart', { ico: 'logout' })}</div></header>
<main style="max-width: 480px; margin: 0 auto; box-sizing: border-box; padding: 64px 16px 40px"><section style="display: flex; flex-direction: column; align-items: flex-start; gap: 12px; padding: 24px; border: 1px solid ${T.border}; border-radius: ${T.r.card}; background: ${T.surface}">
<span style="width: 44px; height: 44px; border-radius: 999px; border: 1px solid ${T.neutral[2]}; background: ${T.neutral[1]}; color: ${T.neutral[0]}; display: flex; align-items: center; justify-content: center">${icon('<rect x="5" y="11" width="14" height="10" rx="2"></rect><path d="M8 11V8a4 4 0 0 1 8 0v3"></path>', 22, 'currentColor', 2)}</span>
<h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; letter-spacing: -0.01em; overflow-wrap: anywhere">{{lostTitle}}</h1>
<p style="margin: 0; color: ${T.text2}">{{lostText}}</p>${when('lostNote', `<p style="margin: 0; color: ${T.text2}">Anything you had not saved was lost.</p>`)}
</section></main></div>`)
export { alert }
