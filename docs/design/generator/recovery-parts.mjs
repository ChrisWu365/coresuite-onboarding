// Slice 42: markup parts of the Platform recovery board: the Owner, Members and Email settings cards, the dialogs and
// the prototype strip. Logic lives in screens-recovery.mjs. The shell and the status badges come from slice 34.
import { T, icon, btn, badge, input, card, alert } from './build.mjs'
import { when, click } from './members-parts.mjs'
import { off, either } from './platform-parts.mjs'

const text = (t) => `<p style="margin: 0; color: ${T.text2}">${t}</p>`
const note = (t) => `<p style="margin: 0; font-size: 13px; color: ${T.muted}">${t}</p>`
const foot = (kind, label, go, busy) => `${when('idle', `${click('secondary', 'Cancel', 'close')}${click(kind, label, go)}`, true)}${when('busy', `${off(btn('secondary', 'Cancel'))}${off(btn(kind, busy))}`)}`
const dialog = (hole, id, title, body, footer) => when(hole, `<div style="position: fixed; inset: 0; z-index: 20; background: rgba(28, 36, 51, 0.32); display: flex; align-items: center; justify-content: center">
<div role="alertdialog" aria-modal="true" aria-labelledby="${id}" style="width: 460px; max-width: calc(100% - 32px); box-sizing: border-box; background: ${T.surface}; border-radius: 12px; box-shadow: 0 16px 40px rgba(28, 36, 51, 0.18); padding: 24px; display: flex; flex-direction: column; gap: 16px">
<h2 id="${id}" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">${title}</h2>${body}
<div style="display: flex; justify-content: flex-end; gap: 8px">${footer}</div></div></div>`)
const reasonField = (hint) => either('eReason', input('Reason', '', { textarea: true, rows: 3, hint }), input('Reason', '', { textarea: true, rows: 3, error: 'Give a reason' }))
const emailField = `${when('eEmail', input('Email', 'dana.lee@example.com', { type: 'email', error: '{{emailErr}}' }))}${when('eEmailNo', input('Email', 'dana.lee@example.com', { type: 'email' }), true)}`

export const dialogs = [
  dialog('dRepl', 'dlg-repl', 'Invite a replacement owner', `${text('Use this when the owners can no longer act, for example the only owner has left and their mailbox is closed. The invitation works for 7 days.')}
${note('The current owners keep their rights. They can revoke this invitation on their Members page.')}${emailField}${reasonField('Kept in the company history. The current owners are told by email.')}`, foot('primary', 'Send invitation', 'sendRepl', 'Sending…')),
  dialog('dRevoke', 'dlg-revoke', 'Revoke invitation', text('Revoke the invitation for {{invEmail}}? The link in their email stops working.'), foot('danger', 'Revoke invitation', 'revoke', 'Revoking…')),
  dialog('dReset', 'dlg-reset', 'Reset two-factor sign-in', `${text('Reset two-factor sign-in for {{rEmail}}? Their sessions end everywhere, in every company they belong to. They are told by email and set up a new authenticator at their next sign-in with their password.')}${reasonField('Kept in the company history.')}`, foot('danger', 'Reset two-factor', 'doReset', 'Resetting…')),
  dialog('dReply', 'dlg-reply', 'Change reply-to address', `${either('eReplyBad', input('Reply-to address (optional)', '{{replyValue}}', { type: 'email', hint: "Replies to this company's emails to candidates and employees go here. Leave empty for none." }), input('Reply-to address (optional)', 'office@harbourcrew', { type: 'email', hint: "Replies to this company's emails to candidates and employees go here. Leave empty for none.", error: 'Enter a valid email address' }))}`,
    `${when('idle', `${when('hasReply', click('ghost', 'Clear address', 'clearReply'))}${click('secondary', 'Cancel', 'close')}${click('primary', 'Save', 'saveReply')}`, true)}${when('busy', `${off(btn('secondary', 'Cancel'))}${off(btn('primary', 'Saving…'))}`)}`),
].join('\n')

const th = (t, w) => `<th scope="col" style="width: ${w}%; padding: 8px 12px; font-size: 12px; font-weight: 500; color: ${T.muted}; background: ${T.subtle}; border-bottom: 1px solid ${T.border}">${t}</th>`
const td = (inner) => `<td style="padding: 10px 12px; color: ${T.text2}; border-bottom: 1px solid #F1F0EC">${inner}</td>`
const rowHtml = `<th scope="row" style="padding: 10px 12px; font-weight: 500; color: ${T.text}; border-bottom: 1px solid #F1F0EC; overflow-wrap: anywhere">{{m.email}}${when('m.you', ` <span style="font-weight: 400; color: ${T.muted}">(You)</span>`)}</th>${td('{{m.role}}')}
${td(`${when('m.set', badge('ok', 'Set up'))}${when('m.notSet', badge('neutral', 'Not set up'))}`)}
<td style="padding: 6px 12px; text-align: right; border-bottom: 1px solid #F1F0EC">${when('m.canReset', click('ghost', 'Reset two-factor', 'm.reset', { size: 'sm' }))}</td>`
// The reset is offered only where there is something to reset, and never on the administrator's own row (AC-34.24).
export const members = card({ title: 'Members', aside: `<span style="font-size: 13px; color: ${T.muted}">{{memberCount}}</span>`, pad: false, body: `${when('hasRows', `<div style="overflow-x: auto"><table class="t" style="width: 100%; min-width: 640px; font-size: 14px; text-align: left"><thead><tr>${th('Email', 40)}${th('Role', 16)}${th('Two-factor', 20)}<th scope="col" style="width: 24%; padding: 8px 12px; background: ${T.subtle}; border-bottom: 1px solid ${T.border}"><span style="position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0)">Actions</span></th></tr></thead><tbody><sc-for list="{{rows}}" as="m" hint-placeholder-count="5"><tr>${rowHtml}</tr></sc-for></tbody></table></div>`, true)}
${when('noRows', `<p style="margin: 0; padding: 24px 20px; text-align: center; color: ${T.muted}">No members yet.</p>`)}` })

export const owner = card({ title: 'Owner', body: `<div style="display: flex; flex-direction: column; align-items: flex-start; gap: 12px">
${when('mailErr', `<div style="width: 100%">${alert('bad', 'The invitation email could not be sent', 'Nothing was saved; try again.')}</div>`)}
${when('pend', `<div style="width: 100%; display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; padding: 10px 12px; border: 1px solid ${T.border}; border-radius: ${T.r.control}"><div style="flex: 1 1 220px; min-width: 0"><div style="font-weight: 500; color: ${T.text}; overflow-wrap: anywhere">{{invEmail}}</div><div style="font-size: 13px; color: ${T.muted}">Replacement owner · ${when('invOpen', 'expires 29 Dec 2026', true)}${when('invExpired', badge('bad', 'Expired'))}</div></div>${click('ghost', 'Resend', 'resend', { size: 'sm' })}${click('ghost', 'Revoke', 'openRevoke', { size: 'sm' })}</div>`)}
${when('ownHas', `${text('This company has an owner. Its owners invite and manage members.')}${click('secondary', 'Invite a replacement owner', 'openRepl')}`)}
${when('ownNone', text('This company has no owner yet. Invite its first owner here, as for a new company.'), true)}</div>` })

export const email = card({ title: 'Email settings', body: `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px"><div style="flex: 1 1 280px; min-width: 0"><div style="font-size: 12px; line-height: 16px; color: ${T.muted}">Reply-to address</div>
${when('hasReply', `<div style="font-weight: 500; color: ${T.text}; overflow-wrap: anywhere">{{replyValue}}</div>`)}${when('hasReplyNo', `<div style="color: ${T.muted}">None: replies are not delivered anywhere</div>`, true)}</div>${click('secondary', 'Change', 'openReply')}</div>` })

const pick = (list) => `<div style="display: flex; flex-wrap: wrap; gap: 4px"><sc-for list="{{${list}}}" as="o" hint-placeholder-count="3"><button type="button" aria-pressed="{{o.on}}" onClick="{{o.pick}}" style="height: 28px; padding: 0 10px; border: 1px solid {{o.line}}; border-radius: ${T.r.pill}; background: {{o.fill}}; color: {{o.ink}}; font: inherit; font-size: 12px; font-weight: 500; cursor: pointer">{{o.label}}</button></sc-for></div>`
export const strip = `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; padding: 8px 12px; border: 1px dashed ${T.borderStrong}; border-radius: ${T.r.card}; font-size: 12px; color: ${T.muted}"><span style="font-weight: 600">Prototype only</span><span>Next attempt</span>${pick('nextOpts')}</div>`
