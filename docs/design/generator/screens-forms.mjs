// Slice 21: the sheet and dialog patterns every form follows (shown over a dimmed employees list).
import { T, icon, btn, input, page } from './build.mjs'

const overlay = (inner, align) => `<div style="position: absolute; inset: 0; background: rgba(28, 36, 51, 0.32); display: flex; ${align}">${inner}</div>`
const sheet = `<aside role="dialog" aria-modal="true" aria-labelledby="sheet-title" style="width: 440px; max-width: 100%; height: 100%; box-sizing: border-box; background: ${T.surface}; box-shadow: -8px 0 24px rgba(28, 36, 51, 0.12); display: flex; flex-direction: column">
<div style="padding: 20px 24px 16px; border-bottom: 1px solid ${T.border}; display: flex; gap: 12px"><div style="flex: 1"><h2 id="sheet-title" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">New site</h2><p style="margin: 4px 0 0; font-size: 13px; color: ${T.text2}">Add a workplace that employees can be assigned to.</p></div><button type="button" aria-label="Close" style="width: 32px; height: 32px; border: none; background: transparent; border-radius: 6px; color: ${T.muted}; cursor: pointer">${icon('<path d="M6 6l12 12M18 6 6 18"></path>')}</button></div>
<div style="flex: 1; overflow: auto; padding: 20px 24px; display: flex; flex-direction: column; gap: 16px">
${input('Name', 'Penrose', { error: 'A site with this name already exists.' })}${input('Address (optional)', '', { textarea: true, rows: 3 })}
</div>
<div style="padding: 16px 24px; border-top: 1px solid ${T.border}; display: flex; justify-content: flex-end; gap: 8px">${btn('secondary', 'Cancel')}${btn('primary', 'Create site')}</div>
</aside>`
const dialog = `<div role="alertdialog" aria-modal="true" aria-labelledby="dlg-title" style="width: 460px; max-width: calc(100% - 32px); box-sizing: border-box; background: ${T.surface}; border-radius: 12px; box-shadow: 0 16px 40px rgba(28, 36, 51, 0.18); padding: 24px; display: flex; flex-direction: column; gap: 16px">
<h2 id="dlg-title" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">Activate worker</h2>
<p style="margin: 0; color: ${T.text2}">This creates Zoe Clarke as an active employee and moves their documents, signed agreement and H&amp;S results to the employee. It cannot be undone, and the candidate's documents can no longer be changed.</p>
<div style="display: flex; justify-content: flex-end; gap: 8px">${btn('secondary', 'Cancel')}${btn('primary', 'Activate worker')}</div></div>`
const dangerDialog = `<div role="alertdialog" aria-modal="true" aria-labelledby="dlg2-title" style="width: 460px; max-width: calc(100% - 32px); box-sizing: border-box; background: ${T.surface}; border-radius: 12px; box-shadow: 0 16px 40px rgba(28, 36, 51, 0.18); padding: 24px; display: flex; flex-direction: column; gap: 16px">
<h2 id="dlg2-title" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">Deactivate site</h2>
<p style="margin: 0; color: ${T.text2}">Penrose has 6 active assignments. Deactivating it will end all 6 active assignments.</p>
<div style="display: flex; justify-content: flex-end; gap: 8px">${btn('secondary', 'Cancel')}${btn('danger', 'Deactivate and end assignments')}</div></div>`
const backdrop = `<div aria-hidden="true" style="display: flex; flex-direction: column; gap: 16px">${['40%', '100%', '100%', '100%'].map((w, i) => `<div style="height: ${i === 0 ? 28 : 120}px; width: ${w}; border-radius: 10px; background: ${i === 0 ? T.hover : T.surface}; border: 1px solid ${T.border}"></div>`).join('')}</div>`
const main = `<h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Forms and dialogs</h1>
<p style="margin: 0; color: ${T.text2}">Create and edit forms open in a sheet from the right; confirmations open in a centred dialog. A destructive confirmation uses the danger button. Neither closes while saving. Longer forms add sections (Edit profile); a form that issues something shown only once turns into its result (New candidate, Result after action).</p>
<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(520px, 1fr)); gap: 20px">
<div style="position: relative; height: 760px; border-radius: 12px; overflow: hidden; border: 1px solid ${T.border}; background: ${T.bg}; padding: 20px">${backdrop}${overlay(sheet, 'justify-content: flex-end')}</div>
<div style="display: flex; flex-direction: column; gap: 20px">
<div style="position: relative; height: 370px; border-radius: 12px; overflow: hidden; border: 1px solid ${T.border}; background: ${T.bg}; padding: 20px">${backdrop}${overlay(dialog, 'align-items: center; justify-content: center')}</div>
<div style="position: relative; height: 370px; border-radius: 12px; overflow: hidden; border: 1px solid ${T.border}; background: ${T.bg}; padding: 20px">${backdrop}${overlay(dangerDialog, 'align-items: center; justify-content: center')}</div>
</div></div>`
page({ file: 'Forms.dc.html', title: 'Forms and dialogs', active: '', main, h: 980 })
