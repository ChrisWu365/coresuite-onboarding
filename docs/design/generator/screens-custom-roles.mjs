// Slice 35: the Roles page of the admin app: system and custom roles, the sheet to create, edit or view one, and the delete dialog.
// One interactive board: the State tweak starts from a situation; ticking follows the same two rules as the server (includes, needs).
import { T, I, icon, badge, chip, btn, card, alert, empty, pageHead, page } from './build.mjs'
import { when, click } from './members-parts.mjs'

I.roles = '<path d="M12 3 4 6v6c0 5 3.5 8 8 9 4.5-1 8-4 8-9V6z"></path><circle cx="12" cy="10" r="2"></circle><path d="M9 16a3 3 0 0 1 6 0"></path>'
const off = (html) => html.replace('<button', '<button disabled aria-disabled="true"').replace('cursor: pointer', 'cursor: not-allowed; opacity: 0.5')
const small = (t, color = T.muted) => `<span style="font-size: 12px; line-height: 18px; color: ${color}">${t}</span>`

// ---------- the page ----------
const th = (t, w, right) => `<th scope="col" style="width: ${w}%; padding: 8px 12px; font-size: 12px; font-weight: 500; color: ${T.muted}; background: ${T.subtle}; border-bottom: 1px solid ${T.border}${right ? '; text-align: right' : ''}">${t}</th>`
const td = (inner, right) => `<td style="padding: 10px 12px; color: ${T.text2}; border-bottom: 1px solid #F1F0EC${right ? '; text-align: right; white-space: nowrap' : ''}">${inner}</td>`
const grid = (list, acts) => `<div style="overflow-x: auto"><table class="t" style="width: 100%; min-width: 720px; font-size: 14px; text-align: left"><thead><tr>${th('Role', 24)}${th('Permissions', 40)}${th('In use', 16)}${th('', 20, true)}</tr></thead><tbody><sc-for list="{{${list}}}" as="r" hint-placeholder-count="3"><tr><th scope="row" style="padding: 10px 12px; font-weight: 500; color: ${T.text}; border-bottom: 1px solid #F1F0EC; overflow-wrap: anywhere">{{r.name}}</th>${td('{{r.summary}}')}${td('{{r.use}}')}${td(acts, true)}</tr></sc-for></tbody></table></div>`
const rowActs = `${when('r.can', click('ghost', 'Edit', 'r.edit', { size: 'sm' }) + click('ghost', 'Delete', 'r.del', { size: 'sm' }), true)}${when('r.cannot', small('Has permissions you do not hold') + ' ' + click('ghost', 'View', 'r.view', { size: 'sm' }))}`
const system = card({ title: 'System roles', aside: small('Every company has these. They cannot be changed.'), pad: false, body: grid('system', click('ghost', 'View', 'r.view', { size: 'sm' })) })
const custom = card({ title: 'Custom roles', pad: false, body: `${when('hasCustom', grid('custom', rowActs), true)}${when('noCustom', empty('No custom roles yet', 'Make a role for a job that the system roles do not fit, such as Payroll or Site supervisor.'))}` })

// ---------- the sheet ----------
const box = `<span aria-hidden="true" style="width: 18px; height: 18px; flex: none; box-sizing: border-box; margin-top: 1px; border-radius: 4px; border: 1px solid {{p.line}}; background: {{p.fill}}; color: #FFFFFF; display: flex; align-items: center; justify-content: center">${when('p.on', icon('<path d="m5 12 5 5 9-10"></path>', 13, 'currentColor', 3))}</span>`
const perm = `<button type="button" role="checkbox" aria-checked="{{p.state}}" aria-disabled="{{p.lock}}" onClick="{{p.toggle}}" style="display: flex; align-items: flex-start; gap: 10px; width: 100%; min-height: 36px; padding: 6px 0; border: none; background: transparent; font: inherit; text-align: left; color: ${T.text}; opacity: {{p.dim}}; cursor: {{p.cursor}}">${box}<span style="display: flex; flex-direction: column"><span style="font-weight: 500">{{p.label}}</span>${small('{{p.text}}')}${when('p.why', small('{{p.why}}', T.text2))}</span></button>${when('p.need', `<p role="alert" style="margin: 0 0 6px 28px; font-size: 12px; font-weight: 500; color: ${T.bad[0]}">{{p.need}}</p>`)}`
const groups = `<sc-for list="{{groups}}" as="g" hint-placeholder-count="4"><fieldset style="margin: 0; padding: 12px 0 8px; border: none; border-top: 1px solid ${T.border}"><legend style="float: left; width: 100%; padding: 0; margin-bottom: 4px; font-size: 13px; font-weight: 600">{{g.title}}</legend><div style="clear: both"><sc-for list="{{g.items}}" as="p" hint-placeholder-count="2">${perm}</sc-for></div></fieldset></sc-for>`
const nameField = `<label style="display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 500">Name<input type="text" maxlength="50" value="{{name}}" onChange="{{type}}" style="height: 40px; box-sizing: border-box; padding: 0 10px; border: 1px solid {{nameLine}}; border-radius: ${T.r.control}; background: ${T.surface}; font: inherit; font-size: 14px; font-weight: 400; color: ${T.text}">${when('eName', `<span role="alert" style="font-size: 12px; font-weight: 500; color: ${T.bad[0]}">{{eName}}</span>`)}</label>`
const sheet = when('sheet', `<div style="position: fixed; inset: 0; z-index: 20; background: rgba(28, 36, 51, 0.32); display: flex; justify-content: flex-end"><div role="dialog" aria-modal="true" aria-labelledby="sh-title" style="width: 560px; max-width: 100%; height: 100%; box-sizing: border-box; background: ${T.surface}; box-shadow: 0 16px 40px rgba(28, 36, 51, 0.18); display: flex; flex-direction: column">
<div style="padding: 20px 24px 12px; display: flex; flex-direction: column; gap: 4px"><h2 id="sh-title" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">{{sheetTitle}}</h2><p style="margin: 0; color: ${T.text2}">{{sheetText}}</p></div>
<div style="flex: 1; overflow-y: auto; padding: 0 24px 16px; display: flex; flex-direction: column; gap: 14px">
${when('eStale', alert('bad', 'Someone else changed this role', 'Reload to see their version. What you entered here is lost.', click('secondary', 'Reload', 'reload', { size: 'sm' })))}
${when('eTop', alert('bad', 'You do not have permission to do this', 'The role holds a permission that you do not hold.'))}
${when('canEdit', nameField, true)}${when('ePerm', `<p role="alert" style="margin: 0; font-size: 13px; font-weight: 500; color: ${T.bad[0]}">{{ePerm}}</p>`)}<div>${groups}</div></div>
<div style="display: flex; justify-content: flex-end; gap: 8px; padding: 12px 24px; border-top: 1px solid ${T.border}">${when('viewing', click('secondary', 'Close', 'close'))}${when('idle', click('secondary', 'Cancel', 'close') + click('primary', '{{saveLabel}}', 'save'), true)}${when('busy', `<span role="status" style="margin-right: auto; align-self: center; font-size: 13px; color: ${T.muted}">Saving...</span>` + off(btn('secondary', 'Cancel')) + off(btn('primary', '{{saveLabel}}')))}</div></div></div>`)

const dialog = when('dDelete', `<div style="position: fixed; inset: 0; z-index: 20; background: rgba(28, 36, 51, 0.32); display: flex; align-items: center; justify-content: center"><div role="alertdialog" aria-modal="true" aria-labelledby="dl-title" style="width: 460px; max-width: calc(100% - 32px); box-sizing: border-box; background: ${T.surface}; border-radius: 12px; padding: 24px; display: flex; flex-direction: column; gap: 16px"><h2 id="dl-title" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">Delete role</h2>
${when('free', `<p style="margin: 0; color: ${T.text2}">Delete {{target}}? Nobody has this role. The history keeps its name.</p>`, true)}${when('inUse', alert('bad', '{{target}} is in use', '{{useText}} Give them another role first, or revoke the invitation.'))}
<div style="display: flex; justify-content: flex-end; gap: 8px">${when('free', click('secondary', 'Cancel', 'close') + click('danger', 'Delete role', 'doDelete'), true)}${when('inUse', click('secondary', 'Close', 'close'))}</div></div></div>`)

const denied = `<section style="max-width: 480px; margin: 40px auto; display: flex; flex-direction: column; gap: 8px; padding: 24px; border: 1px solid ${T.border}; border-radius: ${T.r.card}; background: ${T.surface}"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">You do not have access to this page</h1></section>`
const main = `${when('allowed', `<div style="display: flex; flex-direction: column; gap: 20px">${pageHead({ title: 'Roles', actions: click('primary', 'New role', 'create', { ico: 'plus' }) })}
${when('flash', alert('ok', '{{flashTitle}}', '{{flashText}}'))}${custom}${system}</div>`, true)}${when('denied', denied)}${sheet}${dialog}`

// ---------- the permissions ----------
const area = (key, title, what) => [title, [[`${key}.read`, `See ${what}`, ''], [`${key}.manage`, `Manage ${what}`, '']]]
const GROUPS = [
  ['Candidates', [['candidates.read', 'See candidates', 'Names, contact details and progress'], ['candidates.manage', 'Manage candidates', 'Invite, ask for changes, approve, activate and close']]],
  ['Employees', [['employees.read', 'See employees', 'Names, contact details, emergency contacts and sites'], ['employees.manage', 'Manage employees', 'Edit profiles, assign to sites and offboard']]],
  ['Sensitive details', [['sensitive_data.read', 'See personal details', 'Reveals IRD number, bank account, tax code, date of birth, address, visa expiry and personal documents'], ['health.read', 'See health answers', 'Reveals health answers and the topics to follow up'], ['pay.read', 'See pay rates', 'Reveals pay rates and the agreements and contracts that state them'], ['sensitive_views.read', 'See who viewed sensitive details', 'The list of views on a candidate or employee']]],
  area('contracts', 'Contracts', 'contracts'), area('contract_templates', 'Contract templates', 'contract templates'), area('hs', 'Health and safety', 'H&amp;S documents'),
  area('sites', 'Sites', 'sites'), area('emails', 'Emails', 'the email log and templates'),
  ['Members and roles', [['members.read', 'See members', 'Members and open invitations'], ['members.invite', 'Invite members', 'Only with roles that hold no more than their own'], ['members.manage', 'Manage members', 'Change roles and remove members'], ['roles.manage', 'Manage roles', 'Create, edit and delete custom roles']]],
]
const INCLUDES = { 'candidates.manage': ['candidates.read', 'contract_templates.read'], 'employees.manage': ['employees.read'], 'contracts.read': ['employees.read', 'candidates.read'], 'contracts.manage': ['contracts.read'], 'contract_templates.manage': ['contract_templates.read'], 'hs.read': ['employees.read'], 'hs.manage': ['hs.read'], 'sites.manage': ['sites.read'], 'emails.read': ['employees.read', 'candidates.read'], 'emails.manage': ['emails.read'], 'members.invite': ['members.read'], 'members.manage': ['members.read'] }
const NEEDS = { 'candidates.manage': ['sensitive_data.read', 'health.read', 'pay.read'] }
const MAP = {
  'Owner: custom and system roles': {}, 'No custom roles yet': { none: true }, 'New role': { sheet: 'new' }, 'New role: nothing entered': { sheet: 'new', tried: true },
  'New role: name already used': { sheet: 'new', name: 'payroll', on: ['pay.read'], err: 'name' }, 'New role: candidates need the sensitive details': { sheet: 'new', name: 'Recruiter', on: ['candidates.manage'], tried: true },
  'New role: saving': { sheet: 'new', name: 'Recruiter', on: ['candidates.read'], busy: true }, 'Edit role': { sheet: 'edit', target: 'Payroll' }, 'Edit role: changed by someone else': { sheet: 'edit', target: 'Payroll', err: 'stale' },
  'Edit role: permission lost meanwhile': { sheet: 'edit', target: 'Payroll', err: 'top' }, 'View a system role': { sheet: 'view', target: 'Admin' },
  'Delete role: not in use': { dlg: true, target: 'Auditor' }, 'Delete role: in use': { dlg: true, target: 'Payroll' },
  'Role manager who is not an Owner': { limited: true }, 'Role manager: new role': { limited: true, sheet: 'new' }, 'Admin: no Roles page': { denied: true },
}
page({
  file: 'Roles.dc.html', title: 'Roles', active: 'roles', main, h: 1100, role: '{{roleLine}}', navIf: { roles: 'allowed' }, extra: { nav: ['Settings', ['roles', 'Roles', 'Roles.dc.html']] },
  state: '{ from: null }', props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Owner: custom and system roles' } },
  vals: `const MAP = ${JSON.stringify(MAP)}, GROUPS = ${JSON.stringify(GROUPS)}, INC = ${JSON.stringify(INCLUDES)}, NEEDS = ${JSON.stringify(NEEDS)};
      const LABEL = {}; GROUPS.forEach((g) => g[1].forEach((p) => { LABEL[p[0]] = p[1]; }));
      const ALL = Object.keys(LABEL), READS = ALL.filter((k) => k.endsWith('.read') && !['sensitive_data.read', 'health.read', 'pay.read', 'sensitive_views.read', 'members.read'].includes(k));
      const start = this.props.state ?? 'Owner: custom and system roles';
      const D = { sheet: '', dlg: false, target: '', name: '', on: [], err: '', tried: false, busy: false, none: false, limited: false, denied: false, flash: '', flashText: '', made: null };
      const BASE = [{ name: 'Auditor', on: ['candidates.read', 'employees.read', 'contracts.read', 'sensitive_views.read'], m: 0, i: 0 }, { name: 'Payroll', on: ['candidates.read', 'employees.read', 'contracts.read', 'sensitive_data.read', 'pay.read'], m: 2, i: 1 }, { name: 'Site supervisor', on: ['employees.read', 'employees.manage', 'sites.read', 'hs.read'], m: 4, i: 0 }];
      const SYS = [{ name: 'Owner', on: ALL, m: 2, i: 0 }, { name: 'Admin', on: ALL.filter((k) => k !== 'roles.manage' && k !== 'sensitive_views.read'), m: 3, i: 1 }, { name: 'Member', on: READS, m: 6, i: 0 }];
      let cur = s.from !== start ? Object.assign({}, D, MAP[start]) : s;
      const list = cur.made || (cur.none ? [] : BASE);
      if (s.from !== start && (cur.sheet === 'edit' || cur.sheet === 'view')) { const r = [...list, ...SYS].find((x) => x.name === cur.target); cur.name = r.name; cur.on = r.on; }
      const set = (n) => this.setState(Object.assign({}, cur, { from: start, flash: '' }, n));
      const mine = cur.limited ? ['employees.read', 'employees.manage', 'sites.read', 'hs.read', 'members.read', 'members.manage', 'roles.manage'] : ALL;
      const by = {}; const add = (k, from) => (INC[k] || []).forEach((x) => { if (!by[x]) { by[x] = from; add(x, k); } }); cur.on.forEach((k) => add(k, k));
      const full = ALL.filter((k) => cur.on.includes(k) || by[k]);
      const view = cur.sheet === 'view';
      const missing = (k) => (full.includes(k) ? NEEDS[k] || [] : []).filter((n) => !full.includes(n));
      const groups = GROUPS.map((g) => ({ title: g[0], items: g[1].filter((p) => !view || full.includes(p[0])).map(([key, label, text]) => {
        const on = full.includes(key), inc = !view && by[key], grant = mine.includes(key), lock = view || !!inc || !grant, need = view ? [] : missing(key);
        return { label, text, on, state: on ? 'true' : 'false', lock: lock ? 'true' : 'false', dim: !view && !grant ? 0.55 : 1, cursor: lock ? 'default' : 'pointer', line: on ? '${T.accent}' : '${T.borderStrong}', fill: on ? '${T.accent}' : '${T.surface}',
          why: inc ? 'Included by ' + LABEL[by[key]] : !view && !grant ? 'You do not hold this permission' : '', need: need.length ? 'Also tick: ' + need.map((n) => LABEL[n]).join(', ') + '. The link sent to a candidate opens all of them.' : '',
          toggle: () => { if (!lock) set({ on: on ? cur.on.filter((k) => k !== key) : [...cur.on, key], err: cur.err === 'name' ? 'name' : '' }); } }; }) })).filter((g) => g.items.length);
      const row = (r) => ({ name: r.name, summary: r.on.length === ALL.length ? 'Everything' : r.on.length + ' of ' + ALL.length + ' permissions', use: r.m || r.i ? r.m + (r.m === 1 ? ' member' : ' members') + (r.i ? ', ' + r.i + ' invited' : '') : 'Not in use',
        can: r.on.every((k) => mine.includes(k)), cannot: !r.on.every((k) => mine.includes(k)),
        view: () => set({ sheet: 'view', target: r.name, name: r.name, on: r.on }), edit: () => set({ sheet: 'edit', target: r.name, name: r.name, on: r.on, err: '', tried: false }), del: () => set({ dlg: true, target: r.name }) });
      const hit = list.find((r) => r.name === cur.target) || { m: 0, i: 0 }, used = hit.m + hit.i > 0;
      const eName = cur.err === 'name' ? 'Another role already has this name.' : cur.tried && !cur.name.trim() ? 'Enter a name.' : '';
      const ePerm = cur.tried && !full.length ? 'Tick at least one permission.' : '';
      return {
        allowed: !cur.denied, denied: cur.denied, roleLine: cur.denied ? 'Admin' : cur.limited ? 'Office manager' : 'Owner', system: SYS.map(row), custom: [...list].sort((a, b) => a.name.localeCompare(b.name)).map(row), hasCustom: list.length > 0, noCustom: !list.length,
        flash: !!cur.flash, flashTitle: cur.flash, flashText: cur.flashText, sheet: !!cur.sheet, canEdit: !!cur.sheet && !view, viewing: view, idle: !view && !cur.busy, busy: cur.busy,
        sheetTitle: view ? cur.name : cur.sheet === 'edit' ? 'Edit role' : 'New role', sheetText: view ? (SYS.some((r) => r.name === cur.name) ? 'A system role. It cannot be changed.' : 'You cannot change this role, because it holds permissions that you do not hold.') : cur.sheet === 'edit' ? 'Members with this role get the change with their next request.' : 'Choose what members with this role may do.',
        saveLabel: cur.sheet === 'edit' ? 'Save changes' : 'Create role', name: cur.name, nameLine: eName ? '${T.bad[0]}' : '${T.borderStrong}', type: (e) => set({ name: e.target.value, err: '' }), eName, ePerm, eStale: cur.err === 'stale', eTop: cur.err === 'top', groups,
        create: () => set({ sheet: 'new', name: '', on: [], err: '', tried: false }), close: () => set({ sheet: '', dlg: false, busy: false, err: '', tried: false }), reload: () => set({ err: '' }),
        save: () => { const n = cur.name.trim(); const same = (r) => r.name.toLowerCase() === n.toLowerCase() && !(cur.sheet === 'edit' && r.name === cur.target);
          if (!n || !full.length || full.some((k) => missing(k).length)) return set({ tried: true });
          if ([...list, ...SYS].some(same)) return set({ err: 'name', tried: true });
          const old = cur.sheet === 'edit' ? hit : { m: 0, i: 0 };
          return set({ made: [...list.filter((r) => !(cur.sheet === 'edit' && r.name === cur.target)), { name: n, on: full, m: old.m, i: old.i }], sheet: '', err: '', tried: false, flash: cur.sheet === 'edit' ? 'Role changed' : 'Role created', flashText: cur.sheet === 'edit' ? 'It applies to the next request of its members.' : 'You can choose it on the Members page now.' }); },
        dDelete: cur.dlg, free: !used, inUse: used, target: cur.target, useText: hit.m + (hit.m === 1 ? ' member has' : ' members have') + ' this role and ' + hit.i + (hit.i === 1 ? ' invitation offers' : ' invitations offer') + ' it.',
        doDelete: () => set({ made: list.filter((r) => r.name !== cur.target), dlg: false, flash: 'Role deleted', flashText: 'The history keeps its name.' })
      };`,
})
