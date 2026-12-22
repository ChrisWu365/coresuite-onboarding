// Slice 34: markup parts of the Platform board: the platform shell (its own header, because it must work for an
// administrator with no company or whose company is suspended), the new company sheet, the dialogs and the prototype
// strip. Logic lives in screens-platform.mjs.
import { T, icon, btn, badge, input, check } from './build.mjs'
import { when, click } from './members-parts.mjs'

export const off = (html) => html.replace('<button', '<button disabled aria-disabled="true"').replace('cursor: pointer', 'cursor: not-allowed; opacity: 0.5')
const text = (t) => `<p style="margin: 0; color: ${T.text2}">${t}</p>`
const status = (t) => `<p role="status" style="margin: 0; display: flex; align-items: center; gap: 8px; font-size: 13px; color: ${T.text2}">${icon('<path d="M12 3a9 9 0 1 0 9 9"></path>', 16)}${t}</p>`
// A field shown with or without its server error: the hole picks the variant.
export const either = (hole, html, err) => when(hole, err) + when(hole + 'No', html, true)
const hint = 'New Zealand time. Leave empty for no end date.'
// Status badges: the tone comes from the status, Expired is an extra danger badge once the last day has passed.
export const badges = (p) => `<span style="display: inline-flex; flex-wrap: wrap; gap: 6px">${when(p + 'Trial', badge('info', 'Trial'))}${when(p + 'Active', badge('ok', 'Active'))}${when(p + 'Due', badge('warn', 'Past due'))}${when(p + 'Susp', badge('bad', 'Suspended'))}${when(p + 'Exp', badge('bad', 'Expired'))}</span>`
const foot = (action) => `${when('idle', `${click('secondary', 'Cancel', 'close')}${action}`, true)}${when('busy', `${off(btn('secondary', 'Cancel'))}${off(btn('primary', 'Saving…'))}`)}`

// ---------- the shell of the platform pages ----------
export const shell = (body) => when('closed', `<div style="min-height: 100vh; font-family: Inter, system-ui, sans-serif; font-size: 14px; line-height: 20px; color: ${T.text}; background: ${T.bg}">
<header style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 10px; min-height: 60px; box-sizing: border-box; padding: 8px 20px; border-bottom: 1px solid ${T.border}"><span aria-hidden="true" style="width: 28px; height: 28px; border-radius: 7px; background: ${T.accent}; color: #FFFFFF; display: flex; align-items: center; justify-content: center; font-weight: 700; font-size: 13px">C</span><span style="font-weight: 600; font-size: 15px">CoreSuite</span><span style="padding-left: 10px; border-left: 1px solid ${T.borderStrong}; font-size: 14px; font-weight: 500; color: ${T.text2}">Platform</span>
<div style="margin-left: auto; display: flex; flex-wrap: wrap; align-items: center; gap: 12px">${when('member', `<a href="#" onClick="{{toShell}}" style="font-size: 14px; font-weight: 500">Back to {{home}}</a>`, true)}${btn('ghost', 'Sign out', { ico: 'logout' })}</div></header>
<main style="box-sizing: border-box; padding: 24px 32px 40px"><div style="max-width: 1240px; margin: 0 auto; display: flex; flex-direction: column; gap: 20px">${body}</div></main></div>`)

// ---------- new company sheet: cannot close while saving ----------
const sheetClose = `<button type="button" aria-label="Close" onClick="{{close}}" style="width: 32px; height: 32px; border: none; background: transparent; border-radius: 6px; color: ${T.muted}; cursor: pointer">${icon('<path d="M6 6l12 12M18 6 6 18"></path>')}</button>`
const newBody = `${either('eName', input('Name', 'Totara Staffing'), input('Name', 'Harbour Crew', { error: 'A company with this name already exists' }))}
<label style="display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 500; color: ${T.text}">Status<select style="height: 40px; padding: 0 10px; border: 1px solid ${T.borderStrong}; border-radius: ${T.r.control}; background: ${T.surface}; font: inherit; font-size: 14px; font-weight: 400; color: ${T.text}"><option>Trial</option><option>Active</option></select></label>
${either('eDate', input('Last day with access (optional)', '2027-03-31', { type: 'date', hint }), input('Last day with access (optional)', '2026-12-01', { type: 'date', hint, error: 'The last day cannot be before today' }))}
${when('busy', status('Creating the company…'))}`
export const newSheet = when('dNew', `<div style="position: fixed; inset: 0; z-index: 20; background: rgba(28, 36, 51, 0.32); display: flex; justify-content: flex-end">
<aside role="dialog" aria-modal="true" aria-labelledby="new-co" style="width: 480px; max-width: 100%; height: 100%; box-sizing: border-box; background: ${T.surface}; box-shadow: -8px 0 24px rgba(28, 36, 51, 0.12); display: flex; flex-direction: column">
<div style="padding: 20px 24px 16px; border-bottom: 1px solid ${T.border}; display: flex; gap: 12px"><div style="flex: 1"><h2 id="new-co" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">New company</h2><p style="margin: 4px 0 0; font-size: 13px; color: ${T.text2}">It starts with the standard roles and email templates and no members. Invite its owner next.</p></div>${when('idle', sheetClose, true)}</div>
<div style="flex: 1; overflow: auto; padding: 20px 24px; display: flex; flex-direction: column; gap: 16px">${newBody}</div>
<div style="padding: 16px 24px; border-top: 1px solid ${T.border}; display: flex; justify-content: flex-end; gap: 8px">${when('idle', `${click('secondary', 'Cancel', 'close')}${click('primary', 'Create company', 'create')}`, true)}${when('busy', `${off(btn('secondary', 'Cancel'))}${off(btn('primary', 'Creating…'))}`)}</div></aside></div>`)

// ---------- dialogs: one decision each ----------
const dialog = (hole, id, title, body, footer) => when(hole, `<div style="position: fixed; inset: 0; z-index: 20; background: rgba(28, 36, 51, 0.32); display: flex; align-items: center; justify-content: center">
<div role="alertdialog" aria-modal="true" aria-labelledby="${id}" style="width: 460px; max-width: calc(100% - 32px); box-sizing: border-box; background: ${T.surface}; border-radius: 12px; box-shadow: 0 16px 40px rgba(28, 36, 51, 0.18); padding: 24px; display: flex; flex-direction: column; gap: 16px">
<h2 id="${id}" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">${title}</h2>${body}
<div style="display: flex; justify-content: flex-end; gap: 8px">${footer}</div></div></div>`)

// Only the changes the state machine allows from the current status are listed (AC-34.11), each with its consequence.
const radios = `<div role="radiogroup" aria-label="New status" style="display: flex; flex-direction: column; gap: 8px"><sc-for list="{{targets}}" as="o" hint-placeholder-count="2"><button type="button" role="radio" aria-checked="{{o.checked}}" onClick="{{o.pick}}" style="display: flex; align-items: flex-start; gap: 10px; padding: 10px 12px; border: 1px solid {{o.line}}; border-radius: ${T.r.control}; background: {{o.fill}}; font: inherit; text-align: left; cursor: pointer"><span style="width: 16px; height: 16px; margin-top: 2px; flex: none; box-sizing: border-box; border-radius: 999px; border: {{o.ring}}; background: ${T.surface}"></span><span style="display: flex; flex-direction: column; gap: 2px"><span style="font-weight: 500; color: ${T.text}">{{o.label}}</span><span style="font-size: 13px; color: ${T.muted}">{{o.note}}</span></span></button></sc-for></div>`
const reason = `${when('needReason', either('eReason', input('Reason', '', { textarea: true, rows: 3, hint: 'Kept in the company history.' }), input('Reason', '', { textarea: true, rows: 3, error: 'Give a reason for suspending' })))}${when('noteOnly', input('Note (optional)', '', { textarea: true, rows: 2 }), true)}`
const statusAct = `${when('actDanger', click('danger', '{{actLabel}}', 'applyStatus'))}${when('actPrimary', click('primary', '{{actLabel}}', 'applyStatus'), true)}`
const dayHint = 'New Zealand time. Access ends at the end of this day.'
const endDay = `${when('hasEnd', either('eExp', input('Last day with access', '{{expValue}}', { type: 'date', hint: dayHint }), input('Last day with access', '2026-12-01', { type: 'date', hint: dayHint, error: 'The last day cannot be before today' })), true)}${when('noEnd', input('Last day with access', '', { type: 'date', hint: 'No end date: access does not end.' }).replace('<input', '<input disabled'))}
${when('noEnd', check('No end date', true).replace('<input', '<input onClick="{{toggleNoEnd}}"'))}${when('hasEnd', check('No end date').replace('<input', '<input onClick="{{toggleNoEnd}}"'), true)}`

export const dialogs = [
  dialog('dRename', 'dlg-rename', 'Rename company', `${text('The new name shows in CoreSuite from the next page its members open.')}${either('eRename', input('Name', '{{newName}}'), input('Name', 'Harbour Crew', { error: 'A company with this name already exists' }))}`, foot(click('primary', 'Save', 'rename'))),
  dialog('dStatus', 'dlg-status', 'Change status of {{cName}}', `${text('Current status: {{cStatusLabel}}.')}${radios}${reason}`, `${when('idle', `${click('secondary', 'Cancel', 'close')}${statusAct}`, true)}${when('busy', `${off(btn('secondary', 'Cancel'))}${off(btn('primary', 'Saving…'))}`)}`),
  dialog('dExpiry', 'dlg-expiry', 'Change last day', `${text('Members of {{cName}} can work until the end of this day. Changing it applies at once.')}${endDay}`, foot(click('primary', 'Save', 'saveExpiry'))),
  dialog('dRevoke', 'dlg-revoke', 'Revoke invitation', text('Revoke the invitation for {{invEmail}}? The link in their email stops working. You can invite the owner again.'), foot(click('danger', 'Revoke invitation', 'revoke'))),
].join('\n')

const pick = (list) => `<div style="display: flex; flex-wrap: wrap; gap: 4px"><sc-for list="{{${list}}}" as="o" hint-placeholder-count="3"><button type="button" aria-pressed="{{o.on}}" onClick="{{o.pick}}" style="height: 28px; padding: 0 10px; border: 1px solid {{o.line}}; border-radius: ${T.r.pill}; background: {{o.fill}}; color: {{o.ink}}; font: inherit; font-size: 12px; font-weight: 500; cursor: pointer">{{o.label}}</button></sc-for></div>`
export const strip = `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; padding: 8px 12px; border: 1px dashed ${T.borderStrong}; border-radius: ${T.r.card}; font-size: 12px; color: ${T.muted}"><span style="font-weight: 600">Prototype only</span><span>Next attempt</span>${pick('nextOpts')}<span>Member of a company</span>${pick('memberOpts')}</div>`
