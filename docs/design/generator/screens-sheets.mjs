// Slice 21/22: the forms that need their own board (sections, or a result state after saving).
// Every other form follows the plain sheet and dialog patterns of Forms.dc.html; README maps each form to its pattern.
import { T, I, icon, btn, input, select, check, page } from './build.mjs'

const overlay = (inner, align) => `<div style="position: absolute; inset: 0; background: rgba(28, 36, 51, 0.32); display: flex; ${align}">${inner}</div>`
const backdrop = `<div aria-hidden="true" style="display: flex; flex-direction: column; gap: 16px">${['40%', '100%', '100%', '100%', '100%'].map((w, i) => `<div style="height: ${i === 0 ? 28 : 140}px; width: ${w}; border-radius: 10px; background: ${i === 0 ? T.hover : T.surface}; border: 1px solid ${T.border}"></div>`).join('')}</div>`
const frame = (inner, h, align = 'justify-content: flex-end') => `<div style="position: relative; height: ${h}px; border-radius: 12px; overflow: hidden; border: 1px solid ${T.border}; background: ${T.bg}; padding: 20px">${backdrop}${overlay(inner, align)}</div>`
const close = `<button type="button" aria-label="Close" style="width: 32px; height: 32px; border: none; background: transparent; border-radius: 6px; color: ${T.muted}; cursor: pointer">${icon('<path d="M6 6l12 12M18 6 6 18"></path>')}</button>`
const sheetHead = (id, title, desc) => `<div style="padding: 20px 24px 16px; border-bottom: 1px solid ${T.border}; display: flex; gap: 12px"><div style="flex: 1"><h2 id="${id}" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">${title}</h2><p style="margin: 4px 0 0; font-size: 13px; color: ${T.text2}">${desc}</p></div>${close}</div>`
const sheet = (id, width, head, body, foot) => `<aside role="dialog" aria-modal="true" aria-labelledby="${id}" style="width: ${width}px; max-width: 100%; height: 100%; box-sizing: border-box; background: ${T.surface}; box-shadow: -8px 0 24px rgba(28, 36, 51, 0.12); display: flex; flex-direction: column">
${head}<div style="flex: 1; overflow: auto; padding: 20px 24px; display: flex; flex-direction: column; gap: 20px">${body}</div>
<div style="padding: 16px 24px; border-top: 1px solid ${T.border}; display: flex; justify-content: flex-end; gap: 8px">${foot}</div></aside>`
// A form section: a heading and a hairline, so a long form scans as three short ones.
const section = (title, inner) => `<fieldset style="margin: 0; padding: 0; border: none; display: flex; flex-direction: column; gap: 14px"><legend style="padding: 0 0 10px; width: 100%; border-bottom: 1px solid ${T.border}; font-size: 13px; font-weight: 600; color: ${T.text}">${title}</legend>${inner}</fieldset>`
const two = (a, b) => `<div style="display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px">${a}${b}</div>`
const when = (hole, html, placeholder = false) => `<sc-if value="{{${hole}}}" hint-placeholder-val="{{ ${placeholder} }}">${html}</sc-if>`
// A disabled button while the request runs: the sheet cannot close and nothing is sent twice.
const busy = (kind, text) => `<button type="button" disabled style="height: 36px; padding: 0 14px; border-radius: 8px; font: inherit; font-weight: 500; opacity: 0.6; cursor: not-allowed; ${kind === 'primary' ? `border: 1px solid ${T.accent}; background: ${T.accent}; color: #FFFFFF` : `border: 1px solid ${T.borderStrong}; background: ${T.surface}; color: ${T.text}`}">${text}</button>`
const status = (text) => `<p role="status" style="margin: 0; display: flex; align-items: center; gap: 8px; font-size: 13px; color: ${T.text2}">${icon('<path d="M12 3a9 9 0 1 0 9 9"></path>', 16)}${text}</p>`
const stateProp = (options) => ({ state: { editor: 'enum', options, default: options[0] } })

// ---------- Edit profile: ten fields in three sections ----------
const editBody = `${when('err', `<div role="alert" style="padding: 10px 12px; border: 1px solid ${T.bad[2]}; border-radius: 8px; background: ${T.bad[1]}; font-size: 13px; color: ${T.bad[0]}">Fix the 2 fields marked below, then save again.</div>`)}
${section('Employment', `${when('ok', input('Full name', 'Aroha Ngata'), true)}${when('err', input('Full name', '', { error: 'Full name is required.' }))}
${when('ok', input('Email', 'aroha.ngata@example.co.nz', { type: 'email' }), true)}${when('err', input('Email', 'aroha.ngata@example', { type: 'email', error: 'Enter a valid email address.' }))}
${two(input('Position title', 'Forklift operator'), input('Start date', '2025-03-03', { type: 'date' }))}`)}
${section('Personal details', `${two(input('Date of birth (optional)', '1994-08-21', { type: 'date' }), input('Phone (optional)', '021 555 0142', { type: 'tel' }))}
${input('Address (optional)', '14 Kowhai Street, Otahuhu, Auckland 1062', { textarea: true, rows: 2 })}`)}
${section('Emergency contact', `${input('Name (optional)', 'Mere Ngata')}${two(input('Phone (optional)', '027 555 0198', { type: 'tel' }), input('Relationship (optional)', 'Sister'))}`)}
<p style="margin: 0; font-size: 12px; color: ${T.muted}">Clear an optional field to remove its value.</p>
${when('saving', status('Saving the profile…'))}`
const editFoot = `${when('idle', btn('secondary', 'Cancel') + btn('primary', 'Save changes'), true)}${when('saving', busy('secondary', 'Cancel') + busy('primary', 'Saving…'))}`
const editSheet = sheet('edit-title', 560, sheetHead('edit-title', 'Edit profile', 'Aroha Ngata · Saving replaces the profile.'), editBody, editFoot)
const editMain = `<h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Edit profile</h1>
<p style="margin: 0; color: ${T.text2}">Opened from “Edit profile” on the employee page. Ten fields are grouped as the detail page groups them; required fields carry no marker, optional ones say so in the label.</p>
${frame(editSheet, 1080)}`
page({ file: 'EditProfile.dc.html', title: 'Edit profile', active: 'employees', main: editMain, h: 1260, props: stateProp(['Editing', 'Field errors', 'Saving']),
  vals: `const st = this.props.state ?? 'Editing'; return { ok: st !== 'Field errors', err: st === 'Field errors', saving: st === 'Saving', idle: st !== 'Saving' };` })

// ---------- New candidate: the form, then the link it issued ----------
const url = 'https://hr.example.co.nz/apply/7Kq2xV9mT4pLw8Rz'
const linkPanel = (sent) => `<div style="display: flex; flex-direction: column; gap: 16px">
<label style="display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 500">Submission link<span style="display: flex; gap: 8px"><input readonly value="${url}" style="flex: 1; min-width: 0; height: 40px; box-sizing: border-box; padding: 0 10px; border: 1px solid ${T.borderStrong}; border-radius: 8px; background: ${T.subtle}; font: inherit; font-size: 13px; font-weight: 400; color: ${T.text}">
<button type="button" onClick="{{copy}}" style="height: 40px; padding: 0 12px; border: 1px solid ${T.borderStrong}; border-radius: 8px; background: ${T.surface}; font: inherit; font-weight: 500; color: ${T.text}; cursor: pointer; display: flex; align-items: center; gap: 6px; white-space: nowrap">{{copyLabel}}</button></span></label>
<dl style="margin: 0; display: grid; grid-template-columns: auto 1fr; gap: 8px 16px; font-size: 13px"><dt style="color: ${T.muted}">Expires</dt><dd style="margin: 0; font-weight: 500">Sun 20 Dec 2026, 2:15 pm (NZ time)</dd><dt style="color: ${T.muted}">Email</dt><dd style="margin: 0; font-weight: 500">${sent ? `<span style="color: ${T.ok[0]}">Sent to ella.hart@example.co.nz</span>` : 'Not sent · share the link yourself'}</dd></dl>
<div role="note" style="display: flex; gap: 10px; padding: 10px 12px; border: 1px solid ${T.warn[2]}; border-radius: 8px; background: ${T.warn[1]}; font-size: 13px; color: ${T.text}"><span style="color: ${T.warn[0]}; display: flex; flex: none">${icon(I.alert, 16, 'currentColor', 2)}</span>This link cannot be shown again. If it is lost, regenerate a new link; the old one stops working.</div></div>`
const candidateFields = `${section('Candidate', `${input('Preferred name', 'Ella')}${input('Email', 'ella.hart@example.co.nz', { type: 'email' })}${input('Mobile phone (optional)', '', { type: 'tel' })}`)}
${section('Offer', `${input('Job role', 'Warehouse assistant')}${two(input('Pay rate (NZD per hour)', '26.50'), input('Start date', '2026-12-15', { type: 'date' }))}
${select('Contract template', ['Standard casual agreement (version 3)', 'Fixed-term agreement (version 1)'])}`)}
<div style="display: flex; flex-direction: column; gap: 10px">${check('Review the details before the agreement is generated', true)}${check('Send the link by email', true)}</div>
${when('creating', status('Creating the candidate… sending the email can take a few seconds.'))}`
const candHead = `${when('form', sheetHead('cand-title', 'New candidate', 'Add a candidate and issue the link they use to submit their details.'), true)}${when('done', sheetHead('cand-title', `<span style="display: flex; align-items: center; gap: 8px"><span style="color: ${T.ok[0]}; display: flex">${icon('<path d="M20 6 9 17l-5-5"></path>', 18, 'currentColor', 2.5)}</span>Candidate created</span>`, 'Give Ella this link so they can fill in their details and upload documents.'))}`
const candBody = `${when('form', candidateFields, true)}${when('sent', linkPanel(true))}${when('unsent', linkPanel(false))}`
const candFoot = `${when('idle', btn('secondary', 'Cancel') + btn('primary', 'Create candidate'), true)}${when('creating', busy('secondary', 'Cancel') + busy('primary', 'Creating…'))}${when('done', btn('primary', 'Done'))}`
const candMain = `<h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">New candidate</h1>
<p style="margin: 0; color: ${T.text2}">After saving, the same sheet shows the link it issued; the server returns it only once. Switch the State tweak to see each step.</p>
${frame(sheet('cand-title', 480, candHead, candBody, candFoot), 900)}`
page({ file: 'NewCandidate.dc.html', title: 'New candidate', active: 'candidates', main: candMain, h: 1080, state: '{ copied: false }',
  props: stateProp(['Form', 'Creating', 'Created · email sent', 'Created · no email']),
  vals: `const st = this.props.state ?? 'Form', done = st.startsWith('Created');
    return { form: !done, done, idle: st === 'Form', creating: st === 'Creating', sent: st === 'Created · email sent', unsent: st === 'Created · no email',
      copyLabel: s.copied ? 'Copied' : 'Copy link', copy: () => this.setState({ copied: true }) };` })

// ---------- Result after action: a dialog that turns into its outcome ----------
const dlg = (id, title, desc, body, foot) => `<div role="dialog" aria-modal="true" aria-labelledby="${id}" style="width: 480px; max-width: calc(100% - 32px); box-sizing: border-box; background: ${T.surface}; border-radius: 12px; box-shadow: 0 16px 40px rgba(28, 36, 51, 0.18); padding: 24px; display: flex; flex-direction: column; gap: 16px">
<div><h2 id="${id}" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">${title}</h2><p style="margin: 4px 0 0; font-size: 13px; color: ${T.text2}">${desc}</p></div>${body}
<div style="display: flex; justify-content: flex-end; gap: 8px">${foot}</div></div>`
const center = 'align-items: center; justify-content: center'
const caption = (t) => `<div style="font-size: 13px; font-weight: 600; color: ${T.text2}">${t}</div>`
const regenAsk = dlg('rg1', 'Regenerate link', 'Issues a new link and invalidates the current one.', check('Send the link by email', true), btn('secondary', 'Cancel') + btn('primary', 'Regenerate link'))
const regenDone = dlg('rg2', 'New submission link', 'Give the candidate this link. The previous link no longer works.', linkPanel(true), btn('primary', 'Done'))
const approveAsk = dlg('ap1', 'Approve &amp; Generate Contract', 'Generates the agreement from the locked template and asks the candidate to continue.',
  input('Pay rate (NZD per hour)', '26.50', { hint: 'Starts at the rate on the candidate record. A start date is asked here only when the record has none.' }), btn('secondary', 'Cancel') + btn('primary', 'Approve &amp; Generate Contract'))
const approveDone = dlg('ap2', 'Agreement generated', 'The candidate continues at step 2 with this new link. The previous link no longer works.', linkPanel(true), btn('primary', 'Done'))
const resultMain = `<h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Result after action</h1>
<p style="margin: 0; color: ${T.text2}">When an action produces something the admin must act on, such as a link shown only once, the dialog stays open and turns into its result instead of closing on a toast. Its only button is Done.</p>
<div style="display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 20px">
<div style="display: flex; flex-direction: column; gap: 8px">${caption('Regenerate link · before')}${frame(regenAsk, 420, center)}</div>
<div style="display: flex; flex-direction: column; gap: 8px">${caption('Regenerate link · after')}${frame(regenDone, 420, center)}</div>
<div style="display: flex; flex-direction: column; gap: 8px">${caption('Approve &amp; Generate Contract · before')}${frame(approveAsk, 440, center)}</div>
<div style="display: flex; flex-direction: column; gap: 8px">${caption('Approve &amp; Generate Contract · after')}${frame(approveDone, 440, center)}</div></div>`
page({ file: 'ActionResult.dc.html', title: 'Result after action', active: 'candidates', main: resultMain, h: 1180, state: '{ copied: false }',
  vals: `return { copyLabel: s.copied ? 'Copied' : 'Copy link', copy: () => this.setState({ copied: true }) };` })

export { overlay, frame, sheet, sheetHead, section, two, when, busy, status, stateProp, dlg, caption, center }
