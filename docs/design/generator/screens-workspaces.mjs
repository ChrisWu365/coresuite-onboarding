// Slice 45: three separate areas. One interactive board: the company workspace, the platform console and the candidate
// portal, how a person moves between them, and where old and signed-out links lead. The strip at the bottom shows the
// address of the page and changes who is signed in. Pages keep their content: only what is around them changes here.
import { T, btn, badge, card, alert, table, input, fieldGrid, link, dim, pageHead, page } from './build.mjs'
import { when, click } from './members-parts.mjs'
import { companyShell, consoleShell, phone, blocked, refused, bare, header, boxed, text, strip } from './workspaces-parts.mjs'

const stat = (label, hole) => `<div style="padding: 16px 20px; display: flex; flex-direction: column; gap: 4px"><span style="font-size: 12px; color: ${T.muted}">${label}</span><span style="font-size: 28px; line-height: 32px; font-weight: 600; font-variant-numeric: tabular-nums">{{${hole}}}</span></div>`
const workforce = card({ title: 'Workforce', pad: false, body: `<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr))">${stat('Active', 'n.0')}${stat('Onboarding', 'n.1')}${stat('Offboarding', 'n.2')}${stat('Not assigned to a site', 'n.3')}</div>` })
const crumb = pageHead({ crumbs: [['Employees', '#'], ['Noor Khan']], title: 'Noor Khan', meta: badge('ok', 'Active') }).replace('href="#"', 'href="#" onClick="{{go.employees}}"')

const main = `${when('pDash', `${pageHead({ title: 'Dashboard' })}${workforce}`, true)}
${when('pEmployee', `${crumb}${card({ title: 'Profile', body: fieldGrid([['Position', 'Warehouse operator'], ['Site', 'Wiri distribution centre'], ['Started', '3 Aug 2026']]) })}`)}
${when('pQueue', `${pageHead({ title: 'Candidates', meta: badge('warn', 'Pending review') })}${card({ pad: false, body: table([['Name', 40], ['Job role', 35], ['Status', 25]], [['Mere Tipene', 'Forklift operator', badge('warn', 'Pending review')], ['Tomasi Vake', 'Packer', badge('warn', 'Pending review')], ['Lin Zhao', 'Packer', badge('warn', 'Pending review')]], 420) })}`)}
${when('pOther', `${pageHead({ title: '{{pageName}}' })}${card({ body: text('This page keeps its content. Only its address and the menus around it change in this slice.') })}`)}
${when('pDenied', boxed('You do not have access to this page.', `${text('Your role at this company does not include it. Ask an owner if you need it.')}${click('secondary', 'Go to the dashboard', 'go.dashboard')}`))}
${when('pMissing', `<div style="display: flex; flex-direction: column; align-items: center; gap: 12px; padding: 48px; text-align: center"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Page not found</h1>${text('The page you are looking for does not exist.')}<a href="#" onClick="{{go.dashboard}}" style="font-weight: 500">Go home</a></div>`)}`

const row = (name, status, last, members) => [link(name), status, last, members]
const consoleMain = `${pageHead({ title: 'Companies', meta: dim('4 companies'), actions: btn('primary', 'New company', { ico: 'plus' }) })}
${card({ pad: false, body: table([['Name', 40], ['Status', 22], ['Last day', 22], ['Members', 16]], [row('Coastal Hire', badge('bad', 'Expired'), '15 Dec 2026', '2'), row('Harbour Crew', badge('ok', 'Active'), 'No end date', '5'), row('Northside Labour', badge('ok', 'Active'), 'No end date', '3'), row('Summit Staffing', badge('bad', 'Suspended'), 'No end date', '2')], 560) })}`

const signIn = bare('vSignIn', '', `<div style="max-width: 400px; margin: 48px auto">${card({ body: `<form onSubmit="{{signIn}}" style="display: flex; flex-direction: column; gap: 16px"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Sign in</h1>${input('Email', 'hr.admin@example.co.nz', { type: 'email' })}${input('Password', 'prototype', { type: 'password' })}${click('primary', 'Sign in', 'signIn')}<p style="margin: 0; font-size: 13px; color: ${T.muted}">The two-factor step follows as today. It is left out here.</p></form>` })}</div>`)
const security = bare('vSecurity', header(''), `<div style="max-width: 560px; margin: 24px auto">${card({ title: 'Account security', body: `<div style="display: flex; flex-direction: column; align-items: flex-start; gap: 12px">${text('This page is unchanged.')}${click('secondary', 'Back to CoreSuite', 'toCompany')}</div>` })}</div>`)
const bar = `<div style="display: flex; gap: 4px">${[T.ok[0], T.accent, T.border, T.border, T.border].map((c) => `<span style="flex: 1; height: 6px; border-radius: 999px; background: ${c}"></span>`).join('')}</div>`
const portal = bare('vPortal', `<header style="height: 56px; box-sizing: border-box; display: flex; align-items: center; gap: 10px; padding: 0 16px; background: ${T.surface}; border-bottom: 1px solid ${T.border}"><span style="font-weight: 600">CoreSuite</span><span style="padding-left: 10px; border-left: 1px solid ${T.borderStrong}; font-weight: 500; color: ${T.text2}">Harbour Crew</span><span style="margin-left: auto; font-size: 12px; color: ${T.muted}">Secure link</span></header>`,
  `<div style="max-width: 640px; margin: 0 auto">${card({ body: `<div style="display: flex; flex-direction: column; gap: 12px"><h1 style="margin: 0; font-size: 20px; line-height: 28px; font-weight: 600">Complete your details</h1><span style="font-size: 13px; font-weight: 600">Step 2 of 5: Right to work</span>${bar}${text('The portal keeps its steps and its look. No sign-in and no sidebar. Only the address changes.')}</div>` })}</div>`)

const leave = when('dLeave', `<div style="position: fixed; inset: 0; z-index: 40; background: rgba(28, 36, 51, 0.32); display: flex; align-items: center; justify-content: center"><div role="alertdialog" aria-modal="true" aria-labelledby="dlg-leave" style="width: 460px; max-width: calc(100% - 32px); box-sizing: border-box; background: ${T.surface}; border-radius: 12px; box-shadow: 0 16px 40px rgba(28, 36, 51, 0.18); padding: 24px; display: flex; flex-direction: column; gap: 16px; font-family: Inter, system-ui, sans-serif; font-size: 14px; line-height: 20px; color: ${T.text}"><h2 id="dlg-leave" style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">Leave {{name}}?</h2>${when('lastOwner', alert('bad', 'You cannot leave yet', 'A company must keep at least one Owner.'))}${text('You will no longer be able to open it. Your account and other companies are unchanged.')}<div style="display: flex; justify-content: flex-end; gap: 8px">${click('secondary', 'Cancel', 'closeLeave')}${click('danger', 'Leave company', 'leave')}</div></div></div>`)

const MAP = {
  'Company workspace': {}, 'Workspace menu open': { menu: 'co' }, 'Account menu open': { menu: 'ac' },
  'One company: plain name': { cos: 'one', plat: false }, 'One company with the platform right': { cos: 'one', menu: 'co' },
  'Collapsed sidebar': { rail: true }, 'Phone: menu open': { view: 'phone', drawer: true },
  'Platform console': { view: 'console', at: 1 }, 'Platform console: menu open': { view: 'console', at: 1, menu: 'co' },
  'Platform console: account menu': { view: 'console', at: 1, menu: 'ac' }, 'Platform console: no company': { view: 'console', cos: 'none', menu: 'co' },
  'Platform refused': { view: 'refused', plat: false },
  'Company suspended': { at: 2 }, 'Company expired': { at: 3 }, 'Access removed while working': { view: 'lost' }, 'No company': { cos: 'none' },
  'Page not in the role': { page: 'denied', role: 'Member', plat: false }, 'Page not found': { page: 'missing' },
  'Signed out: employee link': { view: 'signin', want: 'employee' }, 'Leave company': { dlg: true }, 'Leave company: last owner': { dlg: true, last: true },
  'Candidate portal': { view: 'portal' },
}
page({
  file: 'Workspaces.dc.html', title: 'Workspaces', h: 900,
  bare: [companyShell(main), consoleShell(consoleMain), phone(workforce), blocked, refused, signIn, security, portal, leave, strip].join('\n'),
  state: '{ from: null }',
  props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Company workspace' } },
  vals: `const MAP = ${JSON.stringify(MAP)};
      const start = this.props.state ?? 'Company workspace';
      const D = { view: 'app', page: 'dashboard', at: 0, cos: 'many', plat: true, role: 'Owner', menu: '', dlg: false, last: false, drawer: false, rail: false, want: '', checks: 0, left: -1 };
      const cur = s.from !== start ? Object.assign({}, D, MAP[start]) : s;
      const set = (n) => this.setState(Object.assign({}, cur, { from: start, menu: '', dlg: false, checks: 0 }, n));
      const all = [['Harbour Crew', '', [18, 6, 1, 3]], ['Northside Labour', '', [42, 9, 2, 0]], ['Summit Staffing', 'suspended', [7, 1, 0, 1]], ['Coastal Hire', 'expired', [11, 0, 0, 2]]];
      const mine = all.map((c, i) => i).filter((i) => i !== cur.left && (cur.cos === 'many' || (cur.cos === 'one' && i === cur.at)));
      const none = mine.length === 0, lost = cur.view === 'lost', app = cur.view === 'app';
      const at = mine.includes(cur.at) ? cur.at : (mine[0] ?? 0), c = all[at];
      const off = app && (none || c[1] !== '');
      const inConsole = cur.view === 'console';
      const PATH = { dashboard: '', employee: '/employees/7f3a', queue: '/candidates?status=PendingReview', employees: '/employees', candidates: '/candidates', contracts: '/contracts', hs: '/hs-documents', outbox: '/email-outbox', templates: '/email-templates', sites: '/sites', members: '/members', denied: '/members', missing: '/no-such-page' };
      const NAME = { employees: 'Employees', candidates: 'Candidates', contracts: 'Contract templates', hs: 'H&S documents', outbox: 'Email outbox', templates: 'Email templates', sites: 'Sites', members: 'Members' };
      const OWNER = { employee: 'employees', queue: 'candidates', denied: 'none', missing: 'none' };
      const keys = ['dashboard', 'candidates', 'employees', 'contracts', 'hs', 'outbox', 'templates', 'sites', 'members'];
      const active = OWNER[cur.page] ?? cur.page, on = {}, offNav = {}, go = {};
      keys.forEach((k) => { on[k] = k === active; offNav[k] = k !== active; go[k] = (e) => { if (e && e.preventDefault) e.preventDefault(); set({ view: cur.view === 'phone' ? 'phone' : 'app', drawer: false, page: k }); }; });
      if (cur.role === 'Member') { on.members = false; offNav.members = false; }
      go.companies = (e) => { if (e && e.preventDefault) e.preventDefault(); set({}); };
      const stop = (fn) => (e) => { if (e && e.preventDefault) e.preventDefault(); fn(); };
      const pills = (list, now, fn) => list.map(([label, v]) => ({ label, on: now === v ? 'true' : 'false', line: now === v ? '${T.accent}' : '${T.borderStrong}', fill: now === v ? '${T.accentSoft}' : '${T.surface}', ink: now === v ? '${T.accent}' : '${T.text2}', pick: () => fn(v) }));
      const toConsole = () => set({ view: 'console', at, drawer: false });
      const url = { console: '/platform', refused: '/platform', signin: '/account/login', security: '/account/security', portal: '/onboard/Xk29…' }[cur.view] ?? '/app' + (cur.view === 'phone' || off || lost ? '' : PATH[cur.page]);
      const others = lost ? mine.filter((i) => i !== at) : mine;
      return {
        shellClass: cur.rail ? 'nav-c' : '', navLabel: cur.rail ? 'Expand menu' : 'Collapse menu', toggleNav: () => set({ rail: !cur.rail }),
        vApp: app && !off, vConsole: inConsole, vPhone: cur.view === 'phone', vBlocked: off || lost, vRefused: cur.view === 'refused', vSignIn: cur.view === 'signin', vSecurity: cur.view === 'security', vPortal: cur.view === 'portal',
        pDash: cur.page === 'dashboard', pEmployee: cur.page === 'employee', pQueue: cur.page === 'queue', pDenied: cur.page === 'denied', pMissing: cur.page === 'missing', pOther: !!NAME[cur.page], pageName: NAME[cur.page] ?? '',
        name: c[0], n: { 0: c[2][0], 1: c[2][1], 2: c[2][2], 3: c[2][3] }, role: cur.role, on, offNav, go, url,
        plat: cur.plat, hasCos: others.length > 0, noCos: others.length === 0, canSwitch: mine.length > 1 || cur.plat, plain: mine.length === 1 && !cur.plat,
        inConsole, inConsoleText: inConsole ? 'true' : 'false', drawer: cur.drawer, openDrawer: () => set({ drawer: true }), closeDrawer: () => set({ drawer: false }),
        companies: others.map((i) => ({ name: all[i][0], blocked: all[i][1] !== '', current: !inConsole && !lost && i === at, checked: !inConsole && !lost && i === at ? 'true' : 'false', pick: () => set({ view: 'app', page: 'dashboard', at: i, left: lost ? at : cur.left, drawer: false }) })),
        mCo: cur.menu === 'co', mCoText: cur.menu === 'co' ? 'true' : 'false', toggleCo: () => set({ menu: cur.menu === 'co' ? '' : 'co' }),
        mAc: cur.menu === 'ac', mAcText: cur.menu === 'ac' ? 'true' : 'false', toggleAc: () => set({ menu: cur.menu === 'ac' ? '' : 'ac' }),
        toConsole: stop(toConsole), toCompany: stop(() => set({ view: 'app', page: 'dashboard', at })), toSecurity: () => set({ view: 'security', drawer: false }),
        signOut: () => set({ view: 'signin', want: '', drawer: false }), signIn: stop(() => set({ view: 'app', page: cur.want || 'dashboard', want: '' })),
        headMenu: others.length > 0, headName: lost ? 'Switch workspace' : c[0],
        bTitle: lost ? 'You no longer have access to ' + c[0] : none ? 'You do not belong to a company yet.' : 'Access for ' + c[0] + (c[1] === 'expired' ? ' has expired' : ' is suspended'),
        bText: lost ? 'An owner or admin removed your access, or you left. Your other companies are unchanged.' : none ? 'Ask the person who manages CoreSuite at your company to add you.' : 'Nobody at this company can use CoreSuite at the moment. Your data is kept. To restore access, please contact your CoreSuite provider.',
        bLost: lost, bCheck: !lost, check: () => set({ checks: cur.checks + 1 }), checkNote: cur.checks > 0 ? (none ? 'You have not been added yet. Checked just now.' : 'There is still no access. Checked just now.') : '',
        dLeave: cur.dlg, lastOwner: cur.last && cur.dlg, openLeave: () => set({ dlg: true, last: false }), closeLeave: () => set({ last: false }),
        leave: () => (cur.last ? set({ dlg: true }) : set(cur.cos === 'one' ? { cos: 'none', view: 'app', page: 'dashboard' } : { left: at, view: 'app', page: 'dashboard' })),
        coOpts: pills([['Several', 'many'], ['One', 'one'], ['None', 'none']], cur.cos, (v) => set({ cos: v, left: -1, view: lost ? 'app' : cur.view })),
        platOpts: pills([['Yes', true], ['No', false]], cur.plat, (v) => set({ plat: v, view: inConsole && !v ? 'refused' : cur.view === 'refused' && v ? 'console' : cur.view })),
        tryDeep: () => set({ view: 'signin', want: 'employee' }), tryOld: () => set({ view: 'app', page: 'queue' }), tryApply: () => set({ view: 'portal' }),
        tryPlatform: () => (cur.plat ? toConsole() : set({ view: 'refused' })), tryUnknown: () => set({ view: 'app', page: 'missing' })
      };`,
})
