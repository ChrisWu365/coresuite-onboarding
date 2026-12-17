// Slice 25: public candidate portal and H&S portal (phone first, no admin shell).
import { T, I, icon, badge, chip, btn, alert, esc, input, select, check, sr, portalPage } from './build.mjs'

const pcard = (inner, extra = '') => `<section style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: 12px; padding: 20px 16px; display: flex; flex-direction: column; gap: 16px${extra}">${inner}</section>`
const bigLink = (href, text) => `<a href="${href}" class="btn-primary" style="display: flex; align-items: center; justify-content: center; width: 100%; height: 48px; border-radius: 8px; border: 1px solid ${T.accent}; background: ${T.accent}; color: #FFFFFF; font-size: 16px; font-weight: 600; text-decoration: none">${text}</a>`
const big = (kind, text, extra = '') => `<button type="button" class="btn-${kind}" style="width: 100%; height: 48px; border-radius: 8px; font: inherit; font-size: 16px; font-weight: 600; cursor: pointer; ${kind === 'primary' ? `border: 1px solid ${T.accent}; background: ${T.accent}; color: #FFFFFF` : `border: 1px solid ${T.borderStrong}; background: ${T.surface}; color: ${T.text}`}${extra}">${text}</button>`
const h1 = (t) => `<h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; letter-spacing: -0.01em">${t}</h1>`
const h2 = (t) => `<h2 style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">${t}</h2>`
const muted = (t) => `<p style="margin: 0; font-size: 14px; color: ${T.text2}">${t}</p>`
const pdf = (title) => `<div role="img" aria-label="${title}, page 1" style="height: 260px; border: 1px solid ${T.border}; border-radius: 8px; background: #F1F0EC; padding: 16px; overflow: hidden"><div style="height: 100%; background: #FFFFFF; border-radius: 4px; padding: 16px; box-sizing: border-box; display: flex; flex-direction: column; gap: 8px">${['70%', '100%', '92%', '96%', '60%', '100%', '88%', '94%', '40%'].map((w, i) => `<span style="height: ${i === 0 ? 10 : 6}px; width: ${w}; border-radius: 3px; background: ${i === 0 ? '#C9C6BF' : '#E6E4DF'}"></span>`).join('')}</div></div>`
const done = (t, extra = '') => `<div style="display: flex; gap: 12px; padding: 14px; border: 1px solid ${T.ok[2]}; border-radius: 10px; background: ${T.ok[1]}"><span style="color: ${T.ok[0]}; display: flex">${icon('<circle cx="12" cy="12" r="9"></circle><path d="m8 12 3 3 5-6"></path>', 20, 'currentColor', 2)}</span><div style="flex: 1; display: flex; flex-direction: column; gap: 10px"><span style="font-weight: 600">${t}</span>${extra}</div></div>`

// ---------- wizard (one artboard, clickable Back / Next) ----------
const labels = ['Your details', 'Right to work', 'Tax and bank', 'Health', 'Review and submit']
const titles = ['Your details', 'Right to work in New Zealand', 'Tax and bank', 'Health declarations', 'Review your details']
const healthQ = ['Do you have a communicable illness or infectious disease?', 'Do you have a skin condition that could affect food handling?', 'Do you have any allergies?', 'Are you fit to work in chiller or cold-storage areas?', 'Are you able to do manual lifting?']
const yesNo = (q, i) => `<fieldset style="margin: 0; padding: 14px; border: 1px solid ${T.border}; border-radius: 10px; display: flex; flex-direction: column; gap: 10px"><legend style="padding: 0 4px; font-weight: 500">${q}</legend><div style="display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 8px">${['Yes', 'No'].map((a) => `<label style="display: flex; align-items: center; gap: 8px; height: 44px; padding: 0 12px; border: 1px solid ${T.borderStrong}; border-radius: 8px; cursor: pointer"><input type="radio" name="h${i}" style="width: 18px; height: 18px; margin: 0; accent-color: ${T.accent}">${a}</label>`).join('')}</div></fieldset>`
const summaryRow = (l, v) => `<div style="display: flex; justify-content: space-between; gap: 12px; padding: 8px 0; border-top: 1px solid #F1F0EC"><span style="color: ${T.muted}; font-size: 14px">${l}</span><span style="font-weight: 500; text-align: right">${v}</span></div>`
const stepBody = [
  `${input('Legal first name', 'Ella')}${input('Legal middle name (optional)', 'Rose')}${input('Legal last name', 'Hart')}${input('Date of birth', '1998-04-02', { type: 'date' })}${input('Residential address', '4/18 Great South Road, Ōtāhuhu, Auckland 1062', { textarea: true, rows: 2 })}${input('Mobile phone', '021 555 0177', { type: 'tel' })}
<div style="display: flex; flex-direction: column; gap: 16px; padding-top: 16px; border-top: 1px solid #F1F0EC"><span style="font-weight: 600">Emergency contact</span>${input('Emergency contact name', 'Sam Hart')}${input('Emergency contact relationship', 'Brother')}${input('Emergency contact phone', '027 555 0133', { type: 'tel' })}</div>`,
  `${select('Right to work status', ['Work visa', 'New Zealand citizen', 'Australian citizen', 'New Zealand resident', 'Student visa'])}${input('Visa expiry date', '2027-06-30', { type: 'date' })}
<div style="display: flex; flex-direction: column; gap: 6px"><span style="font-size: 13px; font-weight: 500">Proof of right to work</span><label style="display: flex; flex-direction: column; align-items: center; gap: 6px; padding: 20px 16px; border: 1.5px dashed ${T.borderStrong}; border-radius: 10px; background: ${T.subtle}; text-align: center; cursor: pointer">${icon('<path d="M12 16V4M7 9l5-5 5 5"></path><path d="M4 16v3a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-3"></path>', 24)}<span style="font-weight: 600; color: ${T.accent}">Take a photo or choose a file</span><span style="font-size: 12px; color: ${T.muted}">A passport, NZ driver licence or visa grant letter. PDF, JPEG or PNG, up to 10 MB.</span><input type="file" style="position: absolute; width: 1px; height: 1px; opacity: 0"></label>
<span style="display: flex; align-items: center; gap: 8px; font-size: 13px; color: ${T.ok[0]}; font-weight: 500">${icon('<path d="m5 12 5 5 9-10"></path>', 16, 'currentColor', 2.25)}Uploaded: visa-grant-letter.pdf. Choose another file to replace it.</span></div>`,
  `${input('IRD number', '49-091-850', { hint: '8 or 9 digits, for example 49-091-850.' })}${select('Tax code', ['M', 'ME', 'M SL', 'ME SL', 'SB', 'S', 'SH', 'ST', 'SA'], { hint: 'The code from your IR330 form.' })}${select('KiwiSaver', ['Enrolled in KiwiSaver', 'Opted out', 'Savings suspension', 'Not eligible'])}${select('KiwiSaver contribution rate', ['3 %', '3.5 %', '4 %', '6 %', '8 %', '10 %'])}${input('Bank account number', '12-3456-7890123-00', { hint: 'For example 12-3456-7890123-00.' })}`,
  `${muted('These help us keep food production safe. Your answers are only seen by HR.')}${healthQ.map(yesNo).join('')}`,
  `${muted('Check everything below, then submit. You can go back to change a step.')}
<div><div style="font-weight: 600; margin-bottom: 4px">Your details</div>${summaryRow('Legal name', 'Ella Rose Hart')}${summaryRow('Date of birth', '2 Apr 1998')}${summaryRow('Mobile phone', '021 555 0177')}${summaryRow('Emergency contact', 'Sam Hart · Brother')}</div>
<div><div style="font-weight: 600; margin-bottom: 4px">Right to work</div>${summaryRow('Status', 'Work visa')}${summaryRow('Visa expiry', '30 Jun 2027')}</div>
<div><div style="font-weight: 600; margin-bottom: 4px">Tax and bank</div>${summaryRow('IRD number', '49-091-850')}${summaryRow('Tax code', 'M')}${summaryRow('KiwiSaver', 'Enrolled · 3 %')}${summaryRow('Bank account', '12-3456-7890123-00')}</div>
<div><div style="font-weight: 600; margin-bottom: 4px">Documents</div>${muted('Your proof of right to work is listed here. You can add other documents, such as qualifications, or leave this empty.')}${summaryRow('visa-grant-letter.pdf', 'Right to work proof')}<div style="margin-top: 10px">${big('secondary', 'Add a document')}</div></div>`,
]
const wizard = `${pcard(`${h1('Complete your details')}
<div style="display: flex; flex-direction: column; gap: 2px"><span style="font-weight: 600">Ella</span><span style="color: ${T.text2}">Warehouse assistant</span></div>
<span style="font-size: 13px; color: ${T.muted}">This link expires 15 Dec 2026.</span>
<div style="display: flex; flex-direction: column; gap: 8px"><span style="font-size: 13px; font-weight: 600">Step {{stepNo}} of 5: {{stepLabel}}</span><div aria-hidden="true" style="display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 4px"><sc-for list="{{bars}}" as="b" hint-placeholder-count="5"><span style="{{b.style}}"></span></sc-for></div></div>`)}
${pcard(`${h2('{{stepTitle}}')}
${stepBody.map((b, i) => `<sc-if value="{{show.s${i}}}" hint-placeholder-val="{{ ${i === 0} }}"><div style="display: flex; flex-direction: column; gap: 16px">${b}</div></sc-if>`).join('\n')}
<div style="display: flex; flex-direction: column; gap: 10px; padding-top: 4px">
<sc-if value="{{notLast}}" hint-placeholder-val="{{ true }}"><button type="button" class="btn-primary" onClick="{{next}}" style="width: 100%; height: 48px; border-radius: 8px; border: 1px solid ${T.accent}; background: ${T.accent}; color: #FFFFFF; font: inherit; font-size: 16px; font-weight: 600; cursor: pointer">Next</button></sc-if>
<sc-if value="{{isLast}}" hint-placeholder-val="{{ false }}">${bigLink('PortalAgreement.dc.html', 'Submit my details')}</sc-if>
<sc-if value="{{hasBack}}" hint-placeholder-val="{{ false }}"><button type="button" class="btn-secondary" onClick="{{back}}" style="width: 100%; height: 48px; border-radius: 8px; border: 1px solid ${T.borderStrong}; background: ${T.surface}; color: ${T.text}; font: inherit; font-size: 16px; font-weight: 600; cursor: pointer">Back</button></sc-if>
</div>`)}
<p style="margin: 0; text-align: center; font-size: 12px; color: ${T.muted}">Your progress is saved at every step.</p>`
const wizardVals = `const step = s.step;
    const labels = ${JSON.stringify(labels)}, titles = ${JSON.stringify(titles)};
    const show = {}; for (let i = 0; i < 5; i++) show['s' + i] = i === step;
    const bars = labels.map((l, i) => ({ style: 'height:6px;border-radius:3px;background:' + (i < step ? '${T.ok[0]}' : i === step ? '${T.accent}' : '${T.border}') }));
    return { stepNo: String(step + 1), stepLabel: labels[step], stepTitle: titles[step], show, bars, hasBack: step > 0,
      notLast: step < 4, isLast: step === 4,
      next: () => this.setState({ step: Math.min(step + 1, 4) }), back: () => this.setState({ step: Math.max(step - 1, 0) }) };`
portalPage({ file: 'PortalWizard.dc.html', title: 'Complete your details', main: wizard, h: 1300, state: '{ step: 0 }', vals: wizardVals })

// ---------- agreement and signature ----------
const agreement = `${pcard(`${h1('Your employment agreement')}${muted('Your details are complete. Read the agreement below, then sign it at the bottom of the page.')}
<div>${summaryRow('Agreement', 'Standard casual agreement')}${summaryRow('Job role', 'Warehouse assistant')}${summaryRow('Pay rate', '$26.50 per hour')}${summaryRow('Start date', '15 Dec 2026')}${summaryRow('Generated', '11 Dec 2026')}</div>
${pdf('Employment agreement')}${big('secondary', 'Download unsigned draft')}`)}
${pcard(`${h2('Sign the agreement')}
${check('I consent to receiving and signing this Individual Employment Agreement electronically under the Contract and Commercial Law Act 2017.', true)}
<div role="tablist" aria-label="Signature method" style="display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); padding: 4px; border-radius: 8px; background: #F1F0EC">
<button type="button" role="tab" aria-selected="{{drawSel}}" onClick="{{pickDraw}}" style="{{drawStyle}}">Draw</button><button type="button" role="tab" aria-selected="{{typeSel}}" onClick="{{pickType}}" style="{{typeStyle}}">Type</button></div>
<sc-if value="{{draw}}" hint-placeholder-val="{{ true }}"><div style="display: flex; flex-direction: column; gap: 8px"><div role="img" aria-label="Signature drawing area" style="height: 150px; border: 1.5px dashed ${T.borderStrong}; border-radius: 10px; background: ${T.subtle}; display: flex; align-items: flex-end; padding: 0 16px 28px"><span style="flex: 1; border-bottom: 1px solid ${T.borderStrong}"></span></div><div style="display: flex; justify-content: space-between; font-size: 13px; color: ${T.muted}"><span>Sign with your finger or mouse</span><button type="button" style="border: none; background: transparent; font: inherit; font-weight: 500; color: ${T.accent}; cursor: pointer">Clear</button></div></div></sc-if>
<sc-if value="{{typed}}" hint-placeholder-val="{{ false }}">${input('Full legal name', 'Ella Rose Hart', { hint: 'It must match the legal name you entered in step 1 (capital letters and extra spaces do not matter).' })}</sc-if>
${bigLink('PortalInduction.dc.html', 'Sign Agreement')}`)}`
portalPage({ file: 'PortalAgreement.dc.html', title: 'Your employment agreement', main: agreement, h: 1320, state: "{ mode: 'draw' }", vals: `const draw = s.mode === 'draw';
    const tab = (on) => 'height:40px;border:none;border-radius:6px;font:inherit;font-size:15px;font-weight:600;cursor:pointer;' + (on ? 'background:#FFFFFF;color:${T.text};box-shadow:0 1px 2px rgba(28,36,51,0.12)' : 'background:transparent;color:${T.text2}');
    return { draw, typed: !draw, drawSel: draw ? 'true' : 'false', typeSel: draw ? 'false' : 'true', drawStyle: tab(draw), typeStyle: tab(!draw),
      pickDraw: () => this.setState({ mode: 'draw' }), pickType: () => this.setState({ mode: 'type' }) };` })

// ---------- H&S induction ----------
const quizQ = (n, q, opts) => `<fieldset style="margin: 0; padding: 0; border: none; display: flex; flex-direction: column; gap: 8px"><legend style="padding: 0; margin-bottom: 8px; font-weight: 600">${n}. ${q}</legend>${opts.map((o) => `<label style="display: flex; align-items: center; gap: 10px; min-height: 44px; padding: 0 12px; border: 1px solid ${T.borderStrong}; border-radius: 8px; cursor: pointer"><input type="radio" name="q${n}" style="width: 18px; height: 18px; margin: 0; accent-color: ${T.accent}">${o}</label>`).join('')}</fieldset>`
const induction = `<div style="display: flex; flex-direction: column; gap: 4px"><span style="font-size: 13px; font-weight: 600; color: ${T.muted}">Step 3</span>${h1('Health &amp; Safety induction')}</div>
${done('Your agreement is signed', big('secondary', 'Download signed agreement'))}
${muted('Read each document to the end, then answer its questions. When every document is done, sign the declaration at the bottom of the page.')}
${pcard(`<div style="display: flex; align-items: center; gap: 10px">${h2('Forklift safety version 1')}<span style="margin-left: auto">${badge('ok', 'Completed')}</span></div>${big('secondary', 'Download document')}`)}
${pcard(`<div style="display: flex; align-items: center; gap: 10px">${h2('Site induction version 3')}</div>${pdf('Site induction')}${big('secondary', 'Download document')}
<div style="display: flex; flex-direction: column; gap: 16px; padding-top: 16px; border-top: 1px solid #F1F0EC">
${quizQ(1, 'Where is the nearest assembly point for the chiller building?', ['Car park by the main gate', 'Loading bay 3', 'Staff room'])}
${quizQ(2, 'Who do you report a near miss to?', ['A co-worker', 'Your site supervisor, the same shift', 'Nobody if no one was hurt'])}
<div style="font-size: 13px; color: ${T.muted}">2 more questions below</div>
${bigLink('PortalStates.dc.html', 'Submit answers')}</div>`)}
${pcard(`${h2('Declaration')}<div style="display: flex; align-items: center; gap: 10px; padding: 14px; border-radius: 10px; background: #F1F0EC; color: ${T.text2}">${icon('<rect x="5" y="11" width="14" height="10" rx="2"></rect><path d="M8 11V8a4 4 0 0 1 8 0v3"></path>', 18)}Complete every document above to unlock the declaration.</div>`)}`
portalPage({ file: 'PortalInduction.dc.html', title: 'Health & Safety induction', main: induction, h: 1660 })

// ---------- link states ----------
const stateCard = (kind, title, text, action = '') => {
  const ic = { warn: '<circle cx="12" cy="12" r="9"></circle><path d="M12 7v5l3 2"></path>', bad: '<circle cx="12" cy="12" r="9"></circle><path d="m15 9-6 6M9 9l6 6"></path>', ok: '<circle cx="12" cy="12" r="9"></circle><path d="m8 12 3 3 5-6"></path>', neutral: '<rect x="5" y="11" width="14" height="10" rx="2"></rect><path d="M8 11V8a4 4 0 0 1 8 0v3"></path>' }[kind]
  return pcard(`<span style="width: 44px; height: 44px; border-radius: 999px; background: ${T[kind][1]}; border: 1px solid ${T[kind][2]}; color: ${T[kind][0]}; display: flex; align-items: center; justify-content: center">${icon(ic, 22, 'currentColor', 2)}</span>${h2(title)}${muted(text)}${action}`)
}
const states = `<div style="display: grid; grid-template-columns: repeat(auto-fill, minmax(280px, 1fr)); gap: 16px; align-items: start">
${stateCard('warn', 'Link expired for your security', 'For your security, this link is no longer valid. We can email you a new one.', big('primary', 'Send me a new link'))}
${stateCard('bad', 'This link is not valid', 'Check that you copied the whole link, or ask HR to send it again.')}
${stateCard('ok', 'Thank you, your details have been submitted', 'Submitted 10 Dec 2026. HR will review them and be in touch if anything is needed.')}
${stateCard('ok', 'Your onboarding is complete', 'Thank you. HR will be in touch about your start. Your signed documents are ready to download.', big('secondary', 'Download signed agreement') + big('secondary', 'Download signed H&amp;S acknowledgement'))}
${stateCard('neutral', 'This application is closed', 'There is nothing more to do here. Please contact HR if you have a question.')}
${stateCard('neutral', 'This page is not available right now', 'Please contact your employer.')}
${stateCard('bad', 'Something went wrong', 'We could not load your form. Please try again.', big('secondary', 'Try again'))}
</div>`
portalPage({ file: 'PortalStates.dc.html', title: 'Portal link states', main: states.replace('<div style="display: grid', '<div style="display: grid'), w: 720, h: 1220 })

// ---------- H&S portal ----------
const hsItem = (title, v, status, desc, dates) => pcard(`<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px">${h2(`${title} v${v}`)}<span style="margin-left: auto">${badge(status === 'Pending' ? 'warn' : 'ok', status)}</span></div>${desc ? muted(desc) : ''}<span style="font-size: 13px; color: ${T.muted}">${dates}</span>${big('secondary', 'Download PDF')}${status === 'Pending' ? big('primary', 'I have read and acknowledge') : ''}`)
const hs = `<div style="display: flex; flex-direction: column; gap: 6px">${h1('Hello Aroha')}${muted('Please read each document and acknowledge it.')}<span style="font-size: 13px; color: ${T.muted}">This link expires 20 Dec 2026.</span></div>
${alert('warn', 'This document has been updated', 'The list has been refreshed.')}
${hsItem('Site induction', 3, 'Pending', 'Site rules, emergency procedures and hazards for our Auckland sites.', 'Assigned 10 Dec 2026')}
${hsItem('Chiller and cold-store safety', 2, 'Pending', '', 'Assigned 10 Dec 2026')}
${hsItem('Forklift safety', 1, 'Acknowledged', '', 'Assigned 2 Jun 2025 · Acknowledged 3 Jun 2025')}`
portalPage({ file: 'HsPortal.dc.html', title: 'Your H&S documents', main: hs, h: 1180 })
