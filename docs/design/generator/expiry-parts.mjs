// Slice 56: markup parts of the Expiry warnings board: the employee's right to work, its dialog, the tasks and the prototype
// strip. Logic lives in screens-expiry-warnings.mjs.
import { T, badge, card, row, select, alert, pageHead } from './build.mjs'
import { when, click } from './members-parts.mjs'
import { either } from './platform-parts.mjs'
import { text, live, foot, dialog } from './corrections-parts.mjs'
import { tasks } from './navigation-parts.mjs'

const dl = (html) => `<dl style="margin: 0">${html}</dl>`
const groupHead = (title, aside) => `<div style="display: flex; align-items: center; gap: 8px; min-height: 32px"><h3 style="margin: 0; font-size: 14px; font-weight: 600">${title}</h3><span style="margin-left: auto; display: flex; gap: 4px">${aside}</span></div>`
const expiry = `{{shownExpiry}} ${when('isExpired', badge('bad', 'Expired', false))}${when('isSoon', badge('warn', 'Expires soon', false))}`
const noAccess = `<span style="font-weight: 400; color: ${T.muted}">You do not have access to these details</span>`
const rightToWork = `${groupHead('Right to work', `${when('canShow', click('ghost', '{{showLabel}}', 'show', { size: 'sm' }))}${when('mayEdit', click('secondary', 'Edit', 'openDialog', { size: 'sm' }), true)}`)}
${either('hasStatus', when('hasStatusNo', dl(row('Status', `<span style="font-weight: 400; color: ${T.muted}">Not recorded</span>`) + when('limited', row('Visa expiry date', noAccess))) + when('limited', text('To enter it, a member needs access to manage employees and to personal details.'))), dl(`${row('Status', '{{statusLabel}}')}${when('visaVisible', row('Visa expiry date', expiry))}${when('visaWithheld', row('Visa expiry date', noAccess))}`))}`
const taxAndBank = `${groupHead('Tax and bank', badge('neutral', 'Read-only', false))}${when('limited', `<p style="margin: 0; padding-top: 8px; color: ${T.muted}">You do not have access to these details</p>`)}${when('noPayroll', text('No payroll details were recorded for this employee.'))}${when('hasPayroll', dl(row('IRD number', '••• ••• 123') + row('Bank account', '•••• 4400')))}`
const events = card({ title: 'History', body: `<ol style="margin: -10px 0 0; padding: 0; list-style: none"><sc-for list="{{events}}" as="h" hint-placeholder-count="2"><li style="display: flex; flex-direction: column; gap: 2px; padding: 10px 0; border-top: 1px solid #F1F0EC"><span style="font-weight: 500">{{h.title}}</span><span style="font-size: 13px; color: ${T.muted}">{{h.meta}}</span></li></sc-for></ol>` })
const views = card({ title: 'Who viewed sensitive details', aside: `<span style="font-size: 13px; color: ${T.muted}">Visible to owners only</span>`, body: `${when('viewed', `<sc-for list="{{views}}" as="v" hint-placeholder-count="1"><p style="margin: 0; padding: 6px 0; color: ${T.text2}">{{v}}</p></sc-for>`)}${when('viewedNo', text('Nobody has viewed these details since this log began.'), true)}` })
export const employee = `<div>${pageHead({ crumbs: [['Employees', '#'], ['{{person}}']], title: '{{person}}', meta: badge('ok', 'Active') })}</div>
<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(340px, 1fr)); gap: 20px; align-items: start"><div style="display: flex; flex-direction: column; gap: 20px">${card({ title: 'Documents', body: text('No documents yet.') })}${views}</div>
<div style="display: flex; flex-direction: column; gap: 20px">${card({ title: 'Payroll & right to work', body: `<div style="display: flex; flex-direction: column; gap: 20px">${when('clash', alert('bad', 'This employee was changed after you opened the page', 'Nothing was saved. Check the details and edit them again.'))}<section>${rightToWork}</section><section>${taxAndBank}</section></div>` })}${events}</div></div>`

// ---------- the dialog ----------
const statuses = ['Choose…', 'New Zealand citizen', 'Australian citizen', 'New Zealand resident', 'Work visa', 'Student visa']
const status = select('Right to work status', []).replace('<select', '<select value="{{status}}" onChange="{{on.status}}"').replace('</select>', `${statuses.map((s) => `<option value="${s}">${s}</option>`).join('')}</select>${when('eStatus', `<span role="alert" style="font-size: 12px; font-weight: 500; color: ${T.bad[0]}">Choose the right to work status.</span>`)}`)
const hint = 'For an interim visa, enter the latest day it can last. It can end earlier, so check again when Immigration New Zealand has decided.'
const date = `${either('eDate', live('Visa expiry date', 'date', { type: 'date', hint }), live('Visa expiry date', 'date', { type: 'date', hint, error: '{{eDateText}}' }))}`
const failed = alert('bad', 'The visa expiry date could not be loaded.', 'Saving is off until it loads, so the stored date is never lost.', click('secondary', 'Retry', 'retry', { size: 'sm' }))
export const dialogs = dialog('dEdit', 'x-edit', 'Edit right to work', `${text('What you checked for {{person}}. Keep a copy of the visa under Documents.')}
${when('loading', `<p role="status" style="margin: 0; font-size: 13px; color: ${T.muted}">Loading the visa expiry date…</p>`)}${when('loadFailed', failed)}
${when('ready', `${status}${when('needsDate', date)}${when('isPast', alert('warn', 'This date has passed', 'The visa counts as expired.'))}${when('serverError', alert('bad', 'This did not work', 'Nothing was changed. Try again.'))}${when('refused', alert('bad', 'You do not have permission to do this.', 'Nothing was changed.'))}`, true)}`,
`${when('ready', foot('primary', 'Save', 'save', 'Saving…'), true)}${when('notReady', click('secondary', 'Cancel', 'close'))}`)
+ dialog('asking', 'x-discard', 'Discard changes?', text('What you entered has not been saved.'), `${click('primary', 'Keep editing', 'keep')}${click('danger', 'Discard changes', 'discard')}`)

// ---------- dashboard and import result ----------
export const dashboard = `${pageHead({ title: 'Dashboard' })}${card({ title: 'Contracts & compliance', pad: false, body: `${tasks('tasks')}${when('noTasks', `<p style="margin: 0; padding: 24px 20px; color: ${T.muted}">Nothing to do here</p>`)}` })}`
export const imported = `${pageHead({ title: 'Import employees' })}${alert('ok', '3 people imported', 'Nobody was skipped. No new site.')}${card({ title: 'What is still to do', body: `<ul style="margin: 0; padding-left: 20px; color: ${T.text2}"><li><strong>Right to work:</strong> none is recorded. The dashboard lists these people until you enter it on their page. CoreSuite can warn you about a visa only when its expiry date is entered. <a href="#" onClick="{{toMissing}}" style="font-weight: 600">See who is missing</a></li></ul>` })}`

const pick = (label, items) => `<span style="display: flex; flex-wrap: wrap; align-items: center; gap: 4px"><span style="margin-right: 4px">${label}</span><sc-for list="{{${items}}}" as="o" hint-placeholder-count="2"><button type="button" aria-pressed="{{o.on}}" onClick="{{o.pick}}" style="height: 28px; padding: 0 10px; border: 1px solid {{o.line}}; border-radius: ${T.r.pill}; background: {{o.fill}}; color: {{o.ink}}; font: inherit; font-size: 12px; font-weight: 500; cursor: pointer">{{o.label}}</button></sc-for></span>`
export const strip = `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 20px; padding: 8px 12px; border: 1px dashed ${T.borderStrong}; border-radius: ${T.r.card}; font-size: 12px; color: ${T.muted}"><span style="font-weight: 600">Prototype only · today is 29 Dec 2026</span>${pick('Screen', 'screens')}${pick('Member', 'access')}${pick('Loading the date', 'loads')}${pick('Next save', 'nexts')}</div>`
