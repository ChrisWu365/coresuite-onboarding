// Slices 46 and 49: closing and correcting a candidate, "Request changes" by email, and putting an offboarding right. One
// interactive board: the State tweak starts from a situation, the dashed strip changes it, and every button works.
import { T, I, icon, badge, btn, card, row, alert, avatar, pageHead, page } from './build.mjs'
import { when, click } from './members-parts.mjs'
import { closeSigned } from './closing-parts.mjs'
import { dialogs, sheet, strip, mail, closedPortal, text } from './corrections-parts.mjs'

const header = ({ initials, name, badges, sub, actions }) => `<section style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; padding: 20px; display: flex; flex-wrap: wrap; align-items: center; gap: 16px">
${avatar(initials, 52)}<div style="flex: 1 1 280px; min-width: 0; display: flex; flex-direction: column; gap: 4px"><div style="display: flex; flex-wrap: wrap; align-items: center; gap: 10px"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; letter-spacing: -0.01em">${name}</h1>${badges}</div><div style="color: ${T.text2}">${sub}</div></div>
<div style="display: flex; flex-wrap: wrap; gap: 8px">${actions}</div></section>`
const history = card({ title: 'History', body: `<ol style="margin: -10px 0 0; padding: 0; list-style: none"><sc-for list="{{events}}" as="h" hint-placeholder-count="3"><li style="display: flex; flex-direction: column; gap: 2px; padding: 10px 0; border-top: 1px solid #F1F0EC"><span style="font-weight: 500">{{h.title}}</span><span style="font-size: 13px; color: ${T.muted}; overflow-wrap: anywhere">{{h.meta}}</span></li></sc-for></ol>` })
const dl = (rows) => `<dl style="margin: -8px 0 0">${rows.map(([l, v]) => row(l, v)).join('')}</dl>`
const columns = (a, b) => `<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(340px, 1fr)); gap: 20px; align-items: start">${a}${b}</div>`

const candidate = `${pageHead({ crumbs: [['Candidates', 'Candidates.dc.html'], ['{{name}}']], title: '' }).replace(/<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 12px"><h1[\s\S]*$/, '</div>')}
${header({
  initials: 'EH', name: '{{name}}', sub: '{{role}} · starts 11 Jan 2027',
  badges: `${when('stInvited', badge('warn', 'Invited'), true)}${when('stReview', badge('warn', 'Pending review'))}${when('stReady', badge('warn', 'Contract ready'))}${when('stSigned', badge('ok', 'Contract signed'))}${when('stActivate', badge('info', 'Ready for activation'))}${when('stClosed', badge('neutral', 'Closed'))}`,
  actions: `${when('canClose', click('danger', 'Close candidate', 'open.close'), true)}${when('canCloseSigned', click('danger', 'Close candidate', 'open.closeSigned'))}${when('stInvited', click('secondary', 'Correct details', 'open.edit'), true)}${when('canRegen', click('secondary', 'Regenerate link', 'open.regen'), true)}${when('stReview', `${click('secondary', 'Request changes', 'open.changes')}${when('full', btn('primary', 'Approve & Generate Contract'), true)}`)}${when('stActivate', btn('primary', 'Activate worker'))}`,
})}
${when('stClosed', alert('info', 'This candidate is closed', '{{closeText}}'))}
${when('signedMeanwhile', alert('bad', 'The candidate has signed the agreement', 'Nothing was closed. Choose “Close candidate” again and say what happened.'))}
${when('asked', alert('info', 'Changes requested', 'Reason: {{mailReason}}'))}
${columns(card({ title: 'Candidate', body: `${dl([['Email', '{{email}}'], ['Job role', '{{role}}'], ['Pay rate', `${when('full', 'Set', true)}${when('limited', `<span style="font-weight: 400; color: ${T.muted}">You do not have access</span>`)}`], ['Start date', '11 Jan 2027'], ['Details', '{{detailsText}}'], ['Agreement', '{{agreement}}']])}${when('hasSigned', `<div style="padding-bottom: 12px">${btn('secondary', 'Download signed agreement')}</div>`)}` }), history)}`

const employee = `${pageHead({ crumbs: [['Employees', 'Main.dc.html'], ['Aroha Ngata']], title: '' }).replace(/<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 12px"><h1[\s\S]*$/, '</div>')}
${header({
  initials: 'AN', name: 'Aroha Ngata', sub: 'Forklift operator · started 3 Mar 2025',
  badges: `${when('offboarding', badge('warn', 'Offboarding'), true)}${when('activeEmp', badge('ok', 'Active'))}`,
  actions: `${when('offboarding', `${click('secondary', 'Cancel offboarding', 'open.cancelOff')}${click('secondary', 'Change last day', 'open.day')}${btn('danger', 'Complete offboarding')}`, true)}${when('activeEmp', click('secondary', 'Start offboarding', 'restart'))}${btn('primary', 'Edit profile')}`,
})}
${when('dayPassed', alert('warn', 'The last day has passed', 'Aroha’s last day was {{dayText}}. Complete the offboarding, change the last day or cancel it.'))}
${columns(`<div style="display: flex; flex-direction: column; gap: 20px">${when('offboarding', card({ title: 'Offboarding', body: dl([['Last day', '{{dayText}}'], ['Notes', 'Moving to Dunedin']]) }), true)}${card({ title: 'Site assignments', body: dl([['Penrose Depot', 'Since 3 Mar 2025']]) })}</div>`, history)}`

const taskRow = (n, title, names, go) => `<a class="task" href="#" onClick="{{${go}}}" style="display: flex; align-items: center; gap: 12px; padding: 12px 20px; border-top: 1px solid #F1F0EC"><span style="width: 32px; height: 32px; flex: none; border-radius: 8px; border: 1px solid ${T.bad[2]}; background: ${T.bad[1]}; color: ${T.bad[0]}; display: flex; align-items: center; justify-content: center; font-weight: 700">${n}</span><span style="flex: 1; min-width: 0"><span style="display: block; font-weight: 600">${title}</span><span style="display: block; font-size: 13px; color: ${T.muted}">${names}</span></span>${badge('bad', 'Overdue', false)}<span style="color: ${T.muted}">${icon(I.chevron)}</span></a>`
const dashboard = `${pageHead({ title: 'Dashboard' })}
${card({ title: 'Contracts and compliance', pad: false, body: `${when('dayPassed', taskRow(1, 'Last day has passed', 'Aroha Ngata · since {{dayText}}', 'toEmp'))}${when('dayPassedNo', `<div style="padding: 24px 20px; color: ${T.muted}">No offboarding is past its last day.</div>`)}` })}
${text('One person opens their page; several open the employee list filtered to Offboarding. On the last day itself the task does not show yet.')}`

const MAP = {
  'Candidate: invited': {}, 'Candidate: in review': { st: 'Review', started: true }, 'Candidate: contract ready': { st: 'Ready', started: true },
  'Candidate: signed': { st: 'Signed', started: true }, 'Close: dialog': { dlg: 'close', st: 'Ready', started: true }, 'Close: no reason': { dlg: 'close', err: 'reason' },
  'Close: done': { st: 'Closed', closeReason: 'Took another job.' },
  'Close after signing: choose': { dlg: 'closeSigned', st: 'Signed', started: true }, 'Close after signing: nothing chosen': { dlg: 'closeSigned', st: 'Signed', started: true, err: 'outcome' },
  'Close after signing: withdrew': { dlg: 'closeSigned', st: 'Signed', started: true, outcome: 'withdrew' }, 'Close after signing: date before signing': { dlg: 'closeSigned', st: 'Signed', started: true, outcome: 'withdrew', toldOn: '2026-12-01', toldBy: 'Phone', err: 'toldOn' },
  'Close after signing: condition': { dlg: 'closeSigned', st: 'Signed', started: true, outcome: 'condition' }, 'Close after signing: another condition without a note': { dlg: 'closeSigned', st: 'Signed', started: true, outcome: 'condition', condition: 'Another condition in the agreement', err: 'note' },
  'Close after signing: induction already signed': { dlg: 'closeSigned', st: 'Activate', started: true, outcome: 'condition', err: 'induction' }, 'Close after signing: error': { dlg: 'closeSigned', st: 'Activate', started: true, outcome: 'error' },
  'Close after signing: saving': { dlg: 'closeSigned', st: 'Signed', started: true, outcome: 'withdrew', toldOn: '2026-12-27', toldBy: 'Phone', busy: true },
  'Close after signing: done': { st: 'Closed', started: true, hadSigned: true, closeReason: '', closeText: 'The candidate withdrew. They told HR on 27 Dec 2026 by phone. Note: Moving to Australia.' },
  'Signed while the dialog was open': { st: 'Signed', started: true, signedMeanwhile: true }, 'Request changes: dialog': { dlg: 'changes', st: 'Review', started: true },
  'Request changes: email sent': { dlg: 'result', res: 'sent', title: 'Changes requested', started: true, asked: true }, 'Email failed': { dlg: 'result', res: 'fail', title: 'Changes requested', started: true, asked: true },
  'Email failed, limited member': { dlg: 'result', res: 'fail', title: 'Changes requested', started: true, asked: true, access: 'limited' },
  'No email asked for': { dlg: 'result', res: 'none', title: 'New submission link' }, 'Regenerate link': { dlg: 'regen' },
  'Correct: sheet': { dlg: 'edit' }, 'Correct: new email': { dlg: 'edit', draft: 'ella.hart@example.co.nz' }, 'Correct: new email, details entered': { dlg: 'edit', started: true, draft: 'ella.hart@example.co.nz' },
  'Correct: email in use': { dlg: 'edit', draft: 'aroha.ngata@example.co.nz', err: 'taken' }, 'Correct: email locked': { dlg: 'edit', started: true, access: 'limited' }, 'Correct: email locked, no pay access': { dlg: 'edit', access: 'limited' }, 'Correct: saving': { dlg: 'edit', busy: true },
  'Changed by someone else': { st: 'Closed', closeReason: 'Took another job.', conflict: true },
  'Offboarding': { scr: 'emp' }, 'Offboarding: cancel': { scr: 'emp', dlg: 'cancelOff' }, 'Offboarding: cancelled': { scr: 'emp', off: false }, 'Offboarding: change last day': { scr: 'emp', dlg: 'day' },
  'Offboarding: last day before start': { scr: 'emp', dlg: 'day', day: '2025-02-01', err: 'day' }, 'Dashboard task': { scr: 'dash' }, 'Email received': { scr: 'mail', asked: true }, 'Link of a closed candidate': { scr: 'link', st: 'Closed' },
}
page({
  file: 'Corrections.dc.html', title: 'Corrections', active: 'candidates', h: 1000, props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Candidate: invited' } }, state: '{ from: null }',
  main: `${strip}
${when('conflict', alert('bad', 'This was changed by someone else', 'Nothing was saved. The page now shows the current state.'))}
${when('scrCand', candidate, true)}${when('scrEmp', employee)}${when('scrDash', dashboard)}${when('scrMail', mail)}${when('scrLink', closedPortal)}
${dialogs}${closeSigned}${sheet}`,
  vals: `const MAP = ${JSON.stringify(MAP)};
      const start = this.props.state ?? 'Candidate: invited';
      const WHY = 'The IRD number does not match the name on your visa. Please check both.';
      const D = { scr: 'cand', st: 'Invited', started: false, access: 'full', next: 'ok', dlg: '', err: '', busy: false, conflict: false, res: '', title: '', send: true, copied: false, asked: false,
        name: 'Ella Hart', role: 'Warehouse assistant', email: 'ella.hrat@example.co.nz', draft: 'ella.hrat@example.co.nz', reason: '', closeReason: '', closeText: '', hadSigned: false, signedMeanwhile: false, outcome: '', toldOn: '', toldBy: '', condition: '', note: '', mailReason: WHY, off: true, day: '2026-12-23', saved: '2026-12-23', log: [] };
      const cur = s.from !== start ? Object.assign({}, D, MAP[start]) : s;
      const set = (n) => this.setState(Object.assign({}, cur, { from: start, conflict: false, signedMeanwhile: false }, n));
      const val = (k) => (e) => set({ [k]: e.target.value, err: '' });
      const nice = (iso) => { const p = iso.split('-'); return Number(p[2]) + ' ' + ['Jan','Feb','Mar','Apr','May','Jun','Jul','Aug','Sep','Oct','Nov','Dec'][Number(p[1]) - 1] + ' ' + p[0]; };
      const full = cur.access === 'full', st = cur.st, now = 'hr.admin@example.co.nz · 28 Dec 2026, 14:15';
      const add = (title, extra) => [{ title, meta: (extra ? extra + ' · ' : '') + now }].concat(cur.log);
      const clash = () => cur.next === 'clash' && (set({ dlg: '', err: '', next: 'ok', conflict: true }), true);
      const mailed = () => cur.next === 'mail' ? 'fail' : 'sent';
      const newMail = cur.draft.trim().toLowerCase() !== cur.email, taken = cur.draft.trim().toLowerCase() === 'aroha.ngata@example.co.nz';
      const opts = (list, on, fn) => list.map(([label, v]) => ({ label, on: on === v, line: on === v ? '${T.accent}' : '${T.borderStrong}', fill: on === v ? '${T.accentSoft}' : '#FFFFFF', ink: on === v ? '${T.accent}' : '${T.text2}', pick: () => fn(v) }));
      const open = (dlg) => () => set({ dlg, err: '', outcome: '', toldOn: '', toldBy: '', condition: '', note: '', reason: '', draft: cur.email, day: cur.saved, send: true, copied: false });
      const OTHER = 'Another condition in the agreement';
      const passed = cur.off && cur.saved < '2026-12-28', eEmail = cur.err === 'taken' || cur.err === 'email';
      const first = cur.scr === 'emp' ? [{ title: 'Offboarding started', meta: 'Last day 23 Dec 2026 · 9 Dec 2026, 10:02' }] : [{ title: 'Candidate created', meta: '22 Dec 2026, 09:15' }];
      return { scrCand: cur.scr === 'cand', scrEmp: cur.scr === 'emp', scrDash: cur.scr === 'dash', scrMail: cur.scr === 'mail', scrLink: cur.scr === 'link',
        stInvited: st === 'Invited', stReview: st === 'Review', stReady: st === 'Ready', stSigned: st === 'Signed', stActivate: st === 'Activate', canCloseSigned: ['Signed', 'Activate'].includes(st), hasSigned: ['Signed', 'Activate'].includes(st) || (st === 'Closed' && cur.hadSigned), signedMeanwhile: cur.signedMeanwhile,
        closeText: cur.closeText || 'Reason: ' + cur.closeReason, note: cur.note, toldOn: cur.toldOn, toldBy: cur.toldBy, condition: cur.condition, oWithdrew: cur.outcome === 'withdrew', oCondition: cur.outcome === 'condition', oError: cur.outcome === 'error',
        hsOpen: st === 'Signed', otherCond: cur.condition === OTHER, namedCond: cur.condition !== OTHER, dCloseSigned: cur.dlg === 'closeSigned',
        eOutcome: cur.err === 'outcome', eOutcomeText: 'Choose what happened.', eToldOn: cur.err === 'toldOn', eToldOnNo: cur.err !== 'toldOn', eToldOnText: 'The date must be between the day they signed (20 Dec 2026) and today.',
        eToldBy: cur.err === 'toldBy', eToldByText: 'Choose how they told you.', eCondition: ['condition', 'induction'].includes(cur.err), eConditionText: cur.err === 'induction' ? 'The candidate has signed the H&S induction. Choose another condition.' : 'Choose a condition.', eNote: cur.err === 'note', eNoteNo: cur.err !== 'note', eNoteText: cur.outcome === 'error' ? 'Say what was wrong.' : 'Name the condition.',
        pick: { oWithdrew: () => set({ outcome: 'withdrew', err: '', note: '' }), oCondition: () => set({ outcome: 'condition', err: '', note: '' }), oError: () => set({ outcome: 'error', err: '', note: '' }) }, stClosed: st === 'Closed',
        canClose: ['Invited', 'Review', 'Ready'].includes(st), canRegen: ['Invited', 'Ready', 'Signed'].includes(st), hasDraft: st === 'Ready', asked: cur.asked && st === 'Invited',
        full, limited: !full, busy: cur.busy, idle: !cur.busy, conflict: cur.conflict, name: cur.name, role: cur.role, email: cur.email, draft: cur.draft, reason: cur.reason, day: cur.day, send: cur.send,
        closeReason: cur.closeReason, mailReason: cur.mailReason, detailsText: cur.started ? 'Entered by the candidate' : 'Nothing entered yet',
        agreement: ['Signed', 'Activate'].includes(st) || (st === 'Closed' && cur.hadSigned) ? 'Signed' : st === 'Ready' ? 'Ready to sign' : st === 'Closed' && cur.hadDraft ? 'Cancelled' : 'Not generated yet', events: cur.log.concat(first),
        dClose: cur.dlg === 'close', dChanges: cur.dlg === 'changes', dRegen: cur.dlg === 'regen', dResult: cur.dlg === 'result', dEdit: cur.dlg === 'edit', dCancelOff: cur.dlg === 'cancelOff', dDay: cur.dlg === 'day',
        eReason: cur.err === 'reason', eReasonNo: cur.err !== 'reason', eReasonText: 'Reason is required.', eEmail, eEmailNo: !eEmail, eEmailText: cur.err === 'taken' ? 'This person is still employed. Complete their offboarding first.' : 'Enter a valid email address.',
        eDay: cur.err === 'day', eDayNo: cur.err !== 'day', eDayText: 'The last day cannot be before the start date (3 Mar 2025).',
        mailLocked: cur.started && !full, mailLockedPay: !cur.started && !full, mailOpen: full, mailChanged: newMail && !eEmail, mailChangedStarted: newMail && cur.started && !eEmail,
        resultTitle: cur.title, rSent: cur.res === 'sent', rNone: cur.res === 'none', rFailFull: cur.res === 'fail' && full, rFailLimited: cur.res === 'fail' && !full,
        copyLabel: cur.copied ? 'Copied' : 'Copy link', copy: () => set({ copied: true }), close: () => set({ dlg: '', err: '', busy: false }),
        on: { reason: val('reason'), name: val('name'), role: val('role'), draft: val('draft'), day: val('day'), toldOn: val('toldOn'), toldBy: val('toldBy'), condition: val('condition'), note: val('note'), send: () => set({ send: !cur.send }) },
        open: { close: open('close'), closeSigned: open('closeSigned'), edit: open('edit'), regen: open('regen'), changes: open('changes'), cancelOff: open('cancelOff'), day: open('day') },
        doClose: () => !cur.reason.trim() ? set({ err: 'reason' }) : clash() || set({ dlg: '', st: 'Closed', hadSigned: false, closeText: '', hadDraft: st === 'Ready', closeReason: cur.reason, log: add('Candidate closed', cur.reason) }),
        doCloseSigned: () => { const o = cur.outcome, n = cur.note.trim();
          if (!o) return set({ err: 'outcome' });
          if (o === 'withdrew' && (cur.toldOn < '2026-12-20' || cur.toldOn > '2026-12-28')) return set({ err: 'toldOn' });
          if (o === 'withdrew' && !cur.toldBy) return set({ err: 'toldBy' });
          if (o === 'condition' && !cur.condition) return set({ err: 'condition' });
          if (!n && (o === 'error' || (o === 'condition' && cur.condition === OTHER))) return set({ err: 'note' });
          if (clash()) return;
          const ways = { Email: 'by email', 'Text message': 'by text message', Phone: 'by phone', 'In person': 'in person', Letter: 'by letter' };
          const said = (o === 'withdrew' ? 'The candidate withdrew. They told HR on ' + nice(cur.toldOn) + ' ' + ways[cur.toldBy] + '.' : o === 'condition' ? 'A condition of the offer was not met: ' + cur.condition + '.' : 'Entered in error or duplicate.') + (n ? ' Note: ' + n : '');
          set({ dlg: '', st: 'Closed', hadSigned: true, closeText: said, log: add('Candidate closed', said) }); },
        doChanges: () => !cur.reason.trim() ? set({ err: 'reason' }) : clash() || set({ dlg: 'result', title: 'Changes requested', res: mailed(), st: 'Invited', asked: true, mailReason: cur.reason, log: add('Changes requested', cur.reason) }),
        doRegen: () => clash() || set({ dlg: 'result', title: 'New submission link', res: cur.send || !full ? mailed() : 'none', log: add('Link regenerated') }),
        doEdit: () => { if (!/^[^@ ]+@[^@ ]+$/.test(cur.draft.trim())) return set({ err: 'email' }); if (taken) return set({ err: 'taken' }); if (clash()) return;
          const what = [newMail && 'email', cur.name !== 'Ella Hart' && 'preferred name', cur.role !== 'Warehouse assistant' && 'job role'].filter(Boolean).join(', ');
          set({ email: cur.draft.trim(), dlg: newMail ? 'result' : '', title: 'Details corrected', res: mailed(), log: what ? add('Details corrected', 'Changed: ' + what) : cur.log }); },
        offboarding: cur.off, activeEmp: !cur.off, dayPassed: passed, dayPassedNo: !passed, dayText: nice(cur.saved), restart: () => set({ off: true, log: add('Offboarding started') }), toEmp: () => set({ scr: 'emp' }),
        doCancelOff: () => clash() || set({ dlg: '', off: false, log: add('Offboarding cancelled', 'Planned last day ' + nice(cur.saved)) }),
        doDay: () => cur.day < '2025-03-03' ? set({ err: 'day' }) : clash() || set({ dlg: '', saved: cur.day, log: cur.day === cur.saved ? cur.log : add('Last day changed', nice(cur.saved) + ' to ' + nice(cur.day)) }),
        screens: opts([['Candidate', 'cand'], ['Employee', 'emp'], ['Dashboard', 'dash'], ['Email received', 'mail'], ['Link of a closed candidate', 'link']], cur.scr, (v) => set({ scr: v, dlg: '', log: [] })),
        stages: opts([['Invited', 'Invited'], ['In review', 'Review'], ['Contract ready', 'Ready'], ['Signed', 'Signed'], ['Ready for activation', 'Activate']], st, (v) => set({ st: v, started: v !== 'Invited', asked: false, dlg: '' })),
        entered: opts([['No', false], ['Yes', true]], cur.started, (v) => set({ started: v })), access: opts([['Full access', 'full'], ['Limited', 'limited']], cur.access, (v) => set({ access: v })),
        nexts: opts([['Works', 'ok'], ['Email fails', 'mail'], ['Someone else changed it', 'clash']], cur.next, (v) => set({ next: v }))
      };`,
})
