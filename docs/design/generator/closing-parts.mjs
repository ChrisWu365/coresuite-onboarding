// Slice 49: closing a candidate who has signed. The dialog asks which of three things happened and shows only the fields of
// the chosen one. Markup and wording live here; screens-corrections.mjs holds the state of the board.
import { T } from './build.mjs'
import { when } from './members-parts.mjs'
import { dialog, field, foot, live, note, text } from './corrections-parts.mjs'

const WAYS = ['Email', 'Text message', 'Phone', 'In person', 'Letter']
const error = (hole) => when(hole, `<span role="alert" style="font-size: 12px; font-weight: 400; color: ${T.bad[0]}">{{${hole}Text}}</span>`)
const options = (list) => list.map((label) => `<option>${label}</option>`).join('')
const select = (label, hole, err, inner) => `<label style="display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 500">${label}<select value="{{${hole}}}" onChange="{{on.${hole}}}" style="height: 40px; padding: 0 10px; border: 1px solid ${T.borderStrong}; border-radius: ${T.r.control}; background: ${T.surface}; font: inherit; font-size: 14px; font-weight: 400; color: ${T.text}"><option value="">Choose</option>${inner}</select>${error(err)}</label>`
const choice = (label, hole) => `<label style="display: flex; align-items: center; gap: 10px; min-height: 28px; font-size: 14px; color: ${T.text}; cursor: pointer"><input type="radio" name="outcome" checked="{{${hole}}}" onChange="{{pick.${hole}}}" style="width: 18px; height: 18px; margin: 0; accent-color: ${T.accent}; flex: none">${label}</label>`
const noteHint = 'Everyone who can open this candidate sees it. Do not write health, identity or bank details.'

const body = `${text('Records what happened with {{name}} and closes the record. This cannot be undone. It does not end a signed agreement.')}
<fieldset style="margin: 0; padding: 0; border: none; display: flex; flex-direction: column; gap: 6px"><legend style="margin-bottom: 6px; padding: 0; font-size: 13px; font-weight: 500">What happened?</legend>
${choice('The candidate withdrew', 'oWithdrew')}${choice('A condition of the offer was not met', 'oCondition')}${choice('Entered in error or duplicate', 'oError')}${error('eOutcome')}</fieldset>
${note('If none of these is true, do not close the candidate here.')}
${when('oWithdrew', `${field('Date they told you', 'toldOn', 'eToldOn', { type: 'date' })}${select('How they told you', 'toldBy', 'eToldBy', options(WAYS))}${live('Note (optional)', 'note', { textarea: true, rows: 3, hint: noteHint })}`)}
${when('oCondition', `${select('Condition', 'condition', 'eCondition', `<option>Right to work</option>${when('hsOpen', '<option>H&amp;S induction not completed</option>', true)}<option>Another condition in the agreement</option>`)}${note('Choose only a condition that the signed agreement states.')}${when('otherCond', field('Which condition', 'note', 'eNote', { textarea: true, rows: 3, hint: noteHint }))}${when('namedCond', live('Note (optional)', 'note', { textarea: true, rows: 3, hint: noteHint }))}`)}
${when('oError', field('What was wrong', 'note', 'eNote', { textarea: true, rows: 3, hint: noteHint }))}
${note('Their link stops working, and they are not told by email: tell them yourself. The signed documents stay here, but the candidate can no longer open them. Send copies if they ask.')}`

export const closeSigned = dialog('dCloseSigned', 'c-close-signed', 'Close candidate', body, foot('danger', 'Close candidate', 'doCloseSigned', 'Closing…', 'Keep open'))
