// Slice 46: markup parts of the Corrections board: the dialogs (close, request changes, new link, cancel offboarding,
// change last day), the correction sheet, the result of an email and the prototype strip. Logic lives in screens-corrections.mjs.
import { T, I, icon, btn, input, alert } from './build.mjs'
import { when, click } from './members-parts.mjs'
import { off, either } from './platform-parts.mjs'

export const text = (t) => `<p style="margin: 0; color: ${T.text2}">${t}</p>`
export const note = (t) => `<p style="margin: 0; font-size: 13px; color: ${T.muted}">${t}</p>`
// Fields the logic reads: the value comes from the state and every keystroke goes back to it.
export const live = (label, hole, opts = {}) => opts.textarea
  ? input(label, '', opts).replace('<textarea', `<textarea value="{{${hole}}}" onChange="{{on.${hole}}}"`)
  : input(label, `{{${hole}}}`, opts).replace('<input', `<input onChange="{{on.${hole}}}"`)
export const field = (label, hole, err, opts) => either(err, live(label, hole, opts), live(label, hole, { ...opts, error: `{{${err}Text}}` }))
export const foot = (kind, label, go, busy, cancel = 'Cancel') => `${when('idle', `${click('secondary', cancel, 'close')}${click(kind, label, go)}`, true)}${when('busy', `${off(btn('secondary', cancel))}${off(btn(kind, busy))}`)}`
export const dialog = (hole, id, title, body, footer) => when(hole, `<div style="position: fixed; inset: 0; z-index: 20; background: rgba(28, 36, 51, 0.32); display: flex; align-items: center; justify-content: center">
<div role="dialog" aria-modal="true" aria-labelledby="${id}" style="width: 480px; max-width: calc(100% - 32px); max-height: calc(100% - 32px); overflow: auto; box-sizing: border-box; background: ${T.surface}; border-radius: 12px; box-shadow: 0 16px 40px rgba(28, 36, 51, 0.18); padding: 24px; display: flex; flex-direction: column; gap: 16px">
<h2 id="${id}" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">${title}</h2>${body}
<div style="display: flex; justify-content: flex-end; gap: 8px">${footer}</div></div></div>`)
const sendBox = `<label style="display: flex; align-items: flex-start; gap: 10px; font-size: 14px; color: ${T.text}; cursor: pointer"><input type="checkbox" checked="{{send}}" onChange="{{on.send}}" style="width: 18px; height: 18px; margin: 1px 0 0; accent-color: ${T.accent}; flex: none">Send the link by email</label>`

// ---------- the result of anything that issues a link (AC-46.24): sent, not asked for, or failed ----------
const linkRow = `<label style="display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 500">Submission link<span style="display: flex; gap: 8px"><input readonly value="https://hr.example.co.nz/onboard/7Kq2xV9mT4pLw8Rz" style="flex: 1; min-width: 0; height: 40px; box-sizing: border-box; padding: 0 10px; border: 1px solid ${T.borderStrong}; border-radius: ${T.r.control}; background: ${T.subtle}; font: inherit; font-size: 13px; font-weight: 400; color: ${T.text}">${click('secondary', '{{copyLabel}}', 'copy')}</span></label>`
const result = `${when('rSent', alert('ok', 'Email sent', 'The link was sent to {{email}}.'))}
${when('rNone', alert('info', 'No email was sent, because you chose not to', 'Copy the link and give it to the candidate yourself.'))}
${when('rFailFull', alert('bad', 'The email could not be sent', 'The change is saved. Copy the link and give it to the candidate yourself.'))}
${when('rFailLimited', alert('bad', 'The email could not be sent', 'The change is saved, and the old link no longer works. Ask a colleague with full access to make a new link.'))}
${when('full', `${linkRow}${note('Valid for 7 days. This link cannot be shown again, and the previous link no longer works.')}`, true)}
${when('limited', note('The link is not shown here because it opens details you do not have access to.'))}`

const reason = (hint) => field('Reason', 'reason', 'eReason', { textarea: true, rows: 4, hint })
export const dialogs = [
  dialog('dClose', 'c-close', 'Close candidate', `${text('Closes the record of Ella Hart. This cannot be undone. Their link stops working, and they are not told by email.')}
${when('hasDraft', text('The agreement that was made but not signed is cancelled. The file is kept.'))}${reason('Everyone who can open this candidate sees it. Do not write health, identity or bank details.')}
${note('To start again with the same person, invite them as a new candidate.')}`, foot('danger', 'Close candidate', 'doClose', 'Closing…', 'Keep open')),
  dialog('dChanges', 'c-changes', 'Request changes', `${text('Ella Hart gets this reason by email with a new link, and can correct their details and submit again. The old link stops working.')}
${reason('The candidate reads this text. Do not write health, identity or bank details: it is sent by email.')}`, foot('primary', 'Request changes', 'doChanges', 'Sending…')),
  dialog('dRegen', 'c-regen', 'Regenerate link', `${text('Makes a new link. The current link stops working.')}${when('full', sendBox, true)}${when('limited', note('The link is sent to the candidate by email.'))}`, foot('primary', 'Regenerate link', 'doRegen', 'Making the link…')),
  dialog('dResult', 'c-result', '{{resultTitle}}', result, click('primary', 'Done', 'close')),
  dialog('dCancelOff', 'c-cancel', 'Cancel offboarding', `${text('Aroha Ngata goes back to the status they had before. The planned last day and the notes are removed; the history keeps the date.')}
${text('H&S documents assigned to others during the offboarding were not assigned to Aroha. Check them afterwards.')}`, foot('primary', 'Cancel offboarding', 'doCancelOff', 'Cancelling…', 'Keep offboarding')),
  dialog('dDay', 'c-day', 'Change last day', `${text('Site assignments end when the offboarding is completed, on the last day saved here.')}${field('Last day', 'day', 'eDay', { type: 'date' })}`, foot('primary', 'Save', 'doDay', 'Saving…')),
].join('\n')

// ---------- correct details: a sheet, only while the candidate is Invited (AC-46.15 to 46.21) ----------
const closeX = `<button type="button" aria-label="Close" onClick="{{close}}" style="width: 32px; height: 32px; border: none; background: transparent; border-radius: 6px; color: ${T.muted}; cursor: pointer">${icon('<path d="M6 6l12 12M18 6 6 18"></path>')}</button>`
const lockedEmail = `${input('Email', '{{email}}', { type: 'email', hint: 'The candidate has already entered details. Changing the email needs access to personal, health and pay details.' }).replace('<input', '<input disabled')}`
// AC-46.35: without access to pay the email is locked even before the candidate has entered anything.
const lockedPay = `${input('Email', '{{email}}', { type: 'email', hint: 'Changing the email needs access to pay details, because the new link leads to the agreement with the pay rate.' }).replace('<input', '<input disabled')}`
export const sheet = when('dEdit', `<div style="position: fixed; inset: 0; z-index: 20; background: rgba(28, 36, 51, 0.32); display: flex; justify-content: flex-end">
<aside role="dialog" aria-modal="true" aria-labelledby="c-edit" style="width: 480px; max-width: 100%; height: 100%; box-sizing: border-box; background: ${T.surface}; box-shadow: -8px 0 24px rgba(28, 36, 51, 0.12); display: flex; flex-direction: column">
<div style="padding: 20px 24px 16px; border-bottom: 1px solid ${T.border}; display: flex; gap: 12px"><div style="flex: 1"><h2 id="c-edit" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">Correct details</h2><p style="margin: 4px 0 0; font-size: 13px; color: ${T.text2}">What HR entered in the invitation. The candidate corrects their own answers through the link.</p></div>${closeX}</div>
<div style="flex: 1; overflow: auto; padding: 20px 24px; display: flex; flex-direction: column; gap: 16px">
${live('Preferred name', 'name')}
${when('mailLocked', lockedEmail)}${when('mailLockedPay', lockedPay)}${when('mailOpen', field('Email', 'draft', 'eEmail', { type: 'email' }), true)}
${when('mailChanged', alert('warn', 'The old link stops working', 'A new link is sent to the new address when you save.'))}
${when('mailChangedStarted', alert('warn', 'The candidate has already entered details', 'They stay, and the new address can open them. If someone else filled them in, close this candidate and invite the right person instead.'))}
${live('Job role', 'role')}
${when('full', input('Pay rate (NZD per hour, optional)', '', { hint: 'Leave empty to keep the current pay rate.' }), true)}
${input('Start date', '2027-01-11', { type: 'date' })}
${when('busy', `<p role="status" style="margin: 0; font-size: 13px; color: ${T.text2}">Saving…</p>`)}</div>
<div style="padding: 16px 24px; border-top: 1px solid ${T.border}; display: flex; justify-content: flex-end; gap: 8px">${foot('primary', 'Save changes', 'doEdit', 'Saving…')}</div></aside></div>`)

// ---------- prototype strip ----------
const pick = (label, list) => `<span style="display: flex; flex-wrap: wrap; align-items: center; gap: 4px"><span style="margin-right: 4px">${label}</span><sc-for list="{{${list}}}" as="o" hint-placeholder-count="3"><button type="button" aria-pressed="{{o.on}}" onClick="{{o.pick}}" style="height: 28px; padding: 0 10px; border: 1px solid {{o.line}}; border-radius: ${T.r.pill}; background: {{o.fill}}; color: {{o.ink}}; font: inherit; font-size: 12px; font-weight: 500; cursor: pointer">{{o.label}}</button></sc-for></span>`
export const strip = `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 20px; padding: 8px 12px; border: 1px dashed ${T.borderStrong}; border-radius: ${T.r.card}; font-size: 12px; color: ${T.muted}"><span style="font-weight: 600">Prototype only</span>${pick('Screen', 'screens')}${when('scrCand', `${pick('Candidate', 'stages')}${pick('Details entered', 'entered')}`, true)}${pick('Member', 'access')}${pick('Next save', 'nexts')}</div>`

// ---------- what the candidate gets ----------
export const mail = `<div style="max-width: 640px; background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; overflow: hidden"><dl style="margin: 0; padding: 16px 20px; border-bottom: 1px solid ${T.border}; display: grid; grid-template-columns: auto 1fr; gap: 4px 16px; font-size: 13px"><dt style="color: ${T.muted}">From</dt><dd style="margin: 0">Harbour Crew</dd><dt style="color: ${T.muted}">To</dt><dd style="margin: 0">{{email}}</dd><dt style="color: ${T.muted}">Subject</dt><dd style="margin: 0; font-weight: 600">Please update your details</dd></dl>
<div style="padding: 20px; display: flex; flex-direction: column; gap: 14px; line-height: 22px"><span>Hello Ella,</span><span>We checked your details and need you to change something:</span><span style="white-space: pre-wrap">{{mailReason}}</span><span>Please correct your details and submit them again using this personal link:</span><span style="color: ${T.accent}; overflow-wrap: anywhere">https://hr.example.co.nz/onboard/7Kq2xV9mT4pLw8Rz</span><span>The link expires on 4 January 2027 01:15 UTC. Do not share it with anyone.</span><span>Kind regards,<br>Harbour Crew</span></div></div>`
export const closedPortal = `<div style="width: 390px; max-width: 100%; box-sizing: border-box; background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; padding: 32px 20px; display: flex; flex-direction: column; align-items: center; gap: 8px; text-align: center"><span style="color: ${T.muted}">${icon(I.infoI, 28)}</span><h2 style="margin: 0; font-size: 17px; line-height: 24px">This application is closed</h2>${text('You can no longer use this link. Please contact HR if you have a question.')}</div>`
