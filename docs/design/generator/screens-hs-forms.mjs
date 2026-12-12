// Slice 24: the H&S forms no plain pattern covers: upload / publish with the quiz editor, and assign to employees.
import { T, icon, btn, input, check, page, fileField } from './build.mjs'
import { frame, sheet, sheetHead, section, when, dlg, caption, center, stateProp } from './screens-sheets.mjs'

const trash = '<path d="M4 7h16"></path><path d="M10 11v6M14 11v6"></path><path d="M6 7l1 13h10l1-13"></path><path d="M9 7V4h6v3"></path>'
const xIcon = '<path d="M6 6l12 12M18 6 6 18"></path>'
const iconBtn = (label, ico, disabled = false) => `<button type="button" aria-label="${label}"${disabled ? ' disabled' : ''} style="width: 32px; height: 32px; flex: none; border: none; background: transparent; border-radius: 6px; color: ${T.muted}; display: flex; align-items: center; justify-content: center; cursor: ${disabled ? 'not-allowed' : 'pointer'}; opacity: ${disabled ? 0.4 : 1}">${icon(ico, 16)}</button>`
const textBox = (value, label, { placeholder = '', error = false } = {}) => `<input aria-label="${label}" value="${value}" placeholder="${placeholder}"${error ? ' aria-invalid="true"' : ''} style="flex: 1; min-width: 0; height: 36px; box-sizing: border-box; padding: 0 10px; border: 1px solid ${error ? T.bad[0] : T.borderStrong}; border-radius: 8px; background: ${T.surface}; font: inherit; font-size: 14px; color: ${T.text}">`
// One question: its text, then each option with a radio that marks the correct answer. 2 to 5 options, 3 to 5 questions.
const question = (n, text, options, correct, errorAt = -1) => `<fieldset style="margin: 0; padding: 14px; border: 1px solid ${T.border}; border-radius: 10px; background: ${T.subtle}; display: flex; flex-direction: column; gap: 10px">
<legend style="padding: 0 6px; font-size: 12px; font-weight: 600; color: ${T.text2}">Question ${n}</legend>
<div style="display: flex; gap: 8px">${textBox(text, `Question ${n} text`, { placeholder: 'Question' })}${iconBtn(`Remove question ${n}`, trash)}</div>
<div style="display: flex; flex-direction: column; gap: 6px; padding-left: 4px">${options.map((o, i) => `<div style="display: flex; align-items: center; gap: 8px">
<input type="radio" name="q${n}" aria-label="Question ${n} option ${i + 1} is correct"${i === correct ? ' checked' : ''} style="width: 16px; height: 16px; margin: 0; accent-color: ${T.ok[0]}; flex: none">
${textBox(o, `Question ${n} option ${i + 1}`, { placeholder: `Option ${i + 1}`, error: i === errorAt })}${i === correct ? `<span style="font-size: 12px; font-weight: 500; color: ${T.ok[0]}; width: 52px">Correct</span>` : '<span style="width: 52px"></span>'}${iconBtn(`Remove question ${n} option ${i + 1}`, xIcon, options.length <= 2)}</div>`).join('')}</div>
<div>${btn('ghost', 'Add option', { size: 'sm', ico: 'plus' })}</div></fieldset>`
const quizQuestions = (errorAt) => `${question(1, 'Where is the nearest assembly point for the chiller building?', ['Car park by the main gate', 'Loading bay 3', 'Staff room'], 0)}
${question(2, 'Who do you report a near miss to?', ['A co-worker', errorAt ? '' : 'Your site supervisor, the same shift', 'Nobody if no one was hurt'], 1, errorAt ? 1 : -1)}
${question(3, 'What must you wear in the chiller at all times?', ['Hi-vis vest and insulated gloves', 'Safety glasses only'], 0)}`
const switchCtl = (on) => `<label style="display: flex; align-items: center; gap: 8px; font-size: 13px; font-weight: 500; cursor: pointer"><span role="switch" aria-checked="${on}" style="width: 32px; height: 18px; border-radius: 999px; background: ${on ? T.accent : T.borderStrong}; position: relative; display: inline-block"><span style="position: absolute; top: 2px; ${on ? 'right' : 'left'}: 2px; width: 14px; height: 14px; border-radius: 999px; background: #FFFFFF"></span></span>Add quiz</label>`
const quizHead = (aside) => `<div style="display: flex; align-items: center; justify-content: space-between; gap: 8px; padding-bottom: 10px; border-bottom: 1px solid ${T.border}"><span style="font-size: 13px; font-weight: 600">Quiz</span>${aside}</div>`
const muted = (t) => `<p style="margin: 0; font-size: 12px; color: ${T.muted}">${t}</p>`
const quizFoot = `<div style="display: flex; align-items: center; gap: 12px">${btn('secondary', 'Add question', { size: 'sm', ico: 'plus' })}<span style="font-size: 12px; color: ${T.muted}">3 of 5 questions</span></div>`
const requiredQuiz = (errorAt) => `<div style="display: flex; flex-direction: column; gap: 12px">${quizHead(`<span style="font-size: 12px; color: ${T.muted}">Required</span>`)}${muted('A mandatory document needs a quiz of 3 to 5 questions. Select the correct answer of each.')}
${quizQuestions(errorAt)}${errorAt ? `<p role="alert" style="margin: 0; font-size: 12px; font-weight: 500; color: ${T.bad[0]}">Question 2: each option must be 1 to 200 characters.</p>` : ''}${quizFoot}</div>`
const details = (mandatory) => section('Document', `<a href="#" style="font-size: 13px; font-weight: 500">Download sample document</a>
${input('Title', 'Chiller safety')}${input('Description (optional)', 'Cold-store hazards, PPE and the emergency exit routes.', { textarea: true, rows: 2 })}
${check('Mandatory: employees must acknowledge it', mandatory)}`)
const fileNew = fileField('File (PDF or Word)', 'PDF or Word (.docx), up to 10 MB', { file: 'Chiller safety.docx', size: '312 KB · Word' })
const head = `${when('isNew', sheetHead('hs-title', 'Upload H&amp;S document', 'PDF or Word (.docx), up to 10 MB. This becomes version 1; a Word file is stored as a PDF.'), true)}${when('isPublish', sheetHead('hs-title', 'Publish new version', 'PDF or Word (.docx), up to 10 MB. This becomes version 4; earlier versions stay downloadable.'))}`
const body = `${when('mandatory', details(true), true)}${when('optional', details(false))}${when('isNew', fileNew, true)}
${when('isPublish', `${fileField('File (PDF or Word)', 'PDF or Word (.docx), up to 10 MB')}${muted('The quiz starts as a copy of version 3. Change it if the document changed.')}`)}
${when('quizOk', requiredQuiz(false), true)}${when('quizErr', requiredQuiz(true))}
${when('optional', `<div style="display: flex; flex-direction: column; gap: 8px">${quizHead(switchCtl(false))}${muted('Optional for a document that is not mandatory. Employees then only read and acknowledge it.')}</div>`)}`
const foot = `${btn('secondary', 'Cancel')}${when('isNew', btn('primary', 'Upload'), true)}${when('isPublish', btn('primary', 'Publish'))}`
const uploadMain = `<h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Upload H&amp;S document · Publish new version</h1>
<p style="margin: 0; color: ${T.text2}">A sheet, not a dialog: with the quiz it is the longest form in the app. Switch the State tweak for the optional document, a quiz error and a new version.</p>
${frame(sheet('hs-title', 640, head, body, foot), 1500)}`
page({ file: 'HsUpload.dc.html', title: 'Upload H&S document', active: 'hs', main: uploadMain, h: 1680,
  props: stateProp(['Mandatory document', 'Optional document', 'Quiz error', 'Publish new version']),
  vals: `const st = this.props.state ?? 'Mandatory document', pub = st === 'Publish new version';
    return { isNew: !pub, isPublish: pub, mandatory: st === 'Mandatory document' || st === 'Quiz error', optional: st === 'Optional document',
      quizOk: st === 'Mandatory document' || pub, quizErr: st === 'Quiz error' };` })

// ---------- Assign H&S document ----------
const staff = [['Aroha Ngata', 'Forklift operator', true], ['Ana Lemalu', 'Warehouse assistant', true], ['Daniel Kim', 'Picker packer', false], ['Hemi Walker', 'Site supervisor', true], ['Liam Brown', 'Warehouse assistant', false], ['Mei Chen', 'Picker packer', false], ['Priya Sharma', 'Forklift operator', false], ['Sam Patel', 'Cold-store hand', false]]
const radio = (label, on) => `<label style="display: flex; align-items: center; gap: 8px; font-size: 14px; cursor: pointer"><input type="radio" name="mode"${on ? ' checked' : ''} style="width: 16px; height: 16px; margin: 0; accent-color: ${T.accent}">${label}</label>`
const list = `<div style="display: flex; flex-direction: column; gap: 8px">
<div style="display: flex; align-items: center; justify-content: space-between">${check('<span style="font-weight: 500">Select all listed</span>')}<span style="font-size: 12px; color: ${T.muted}">3 of 8 selected</span></div>
<ul aria-label="Eligible employees" style="margin: 0; padding: 4px; list-style: none; max-height: 256px; overflow: auto; border: 1px solid ${T.border}; border-radius: 8px">${staff.map(([n, p, on]) => `<li style="padding: 6px 8px; border-radius: 6px${on ? `; background: ${T.accentSoft}` : ''}">${check(`<span style="flex: 1">${n}</span><span style="font-size: 13px; color: ${T.muted}">${p}</span>`, on)}</li>`).join('')}</ul></div>`
const assignAsk = dlg('as1', 'Assign H&amp;S document', 'Assigns the current version of Chiller safety. Employees who already have it are skipped.',
  `<fieldset style="margin: 0; padding: 0; border: none; display: flex; gap: 20px"><legend style="position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0)">Who to assign</legend>${radio('Selected employees', true)}${radio('All eligible employees', false)}</fieldset>${list}`,
  btn('secondary', 'Cancel') + btn('primary', 'Assign'))
const assignDone = dlg('as2', 'Assign H&amp;S document', 'Assigns the current version of Chiller safety. Employees who already have it are skipped.',
  `<div role="status" style="display: flex; gap: 10px; padding: 12px; border: 1px solid ${T.ok[2]}; border-radius: 8px; background: ${T.ok[1]}"><span style="color: ${T.ok[0]}; display: flex">${icon('<path d="M20 6 9 17l-5-5"></path>', 18, 'currentColor', 2.5)}</span><div><div style="font-weight: 600">Assigned 2</div><div style="font-size: 13px; color: ${T.text2}">1 already assigned</div></div></div>`,
  btn('primary', 'Close'))
const assignMain = `<h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Assign H&amp;S document</h1>
<p style="margin: 0; color: ${T.text2}">Opened from “Assign” on an H&amp;S document. The dialog turns into its result; “All eligible employees” hides the list.</p>
<div style="display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 20px">
<div style="display: flex; flex-direction: column; gap: 8px">${caption('Before')}${frame(assignAsk, 640, center)}</div>
<div style="display: flex; flex-direction: column; gap: 8px">${caption('After')}${frame(assignDone, 640, center)}</div></div>`
page({ file: 'HsAssign.dc.html', title: 'Assign H&S document', active: 'hs', main: assignMain, h: 860 })
