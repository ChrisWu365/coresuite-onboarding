// Slice 37: several companies, and a company without access. One interactive board: choose a company in the sidebar, or
// start from a situation with the State tweak. The portal's neutral state is on PortalStates.dc.html.
import { T, I, icon, btn, card, input, alert, pageHead, page } from './build.mjs'

const when = (hole, html, placeholder = false) => `<sc-if value="{{${hole}}}" hint-placeholder-val="{{ ${placeholder} }}">${html}</sc-if>`
const lock = '<rect x="5" y="11" width="14" height="10" rx="2"></rect><path d="M8 11V8a4 4 0 0 1 8 0v3"></path>'
const upDown = '<path d="m8 9 4-4 4 4"></path><path d="m8 15 4 4 4-4"></path>'
const tick = '<path d="M20 6 9 17l-5-5"></path>'

// The menu button names the current company; the menu lists every company of the user, those without access marked in words.
const menu = (side) => when('menuOpen', `<div role="menu" aria-label="Companies" style="position: absolute; z-index: 5; top: 44px; ${side}: 0; width: 264px; box-sizing: border-box; padding: 4px; border: 1px solid ${T.border}; border-radius: ${T.r.card}; background: ${T.surface}; box-shadow: 0 8px 24px rgba(28, 36, 51, 0.12); display: flex; flex-direction: column">
<sc-for list="{{companies}}" as="c" hint-placeholder-count="4"><button class="btn-ghost" type="button" role="menuitemradio" aria-checked="{{c.checked}}" onClick="{{c.pick}}" style="display: flex; align-items: center; gap: 8px; width: 100%; min-height: 36px; padding: 6px 8px; border: none; border-radius: ${T.r.control}; background: transparent; font: inherit; font-size: 14px; text-align: left; color: ${T.text}; cursor: pointer"><span style="width: 16px; flex: none; display: flex; color: ${T.accent}"><sc-if value="{{c.current}}" hint-placeholder-val="{{ false }}">${icon(tick, 16, 'currentColor', 2.25)}</sc-if></span><span style="flex: 1; min-width: 0; overflow-wrap: anywhere">{{c.name}}</span><sc-if value="{{c.blocked}}" hint-placeholder-val="{{ false }}"><span style="font-size: 12px; color: ${T.muted}; white-space: nowrap">No access</span></sc-if></button></sc-for>
</div>`)
const switcher = (side, width) => `<div style="position: relative; ${width}"><button class="btn-secondary" type="button" aria-haspopup="menu" aria-expanded="{{menuState}}" aria-label="{{switchLabel}}" title="{{switchLabel}}" onClick="{{toggleMenu}}" style="display: flex; align-items: center; justify-content: center; gap: 8px; width: 100%; height: 36px; box-sizing: border-box; padding: 0 10px; border: 1px solid ${T.border}; border-radius: ${T.r.control}; background: ${T.surface}; font: inherit; font-size: 13px; font-weight: 600; color: ${T.text}; cursor: pointer"><span style="display: flex; color: ${T.muted}">${icon(I.sites)}</span><span class="lbl" style="flex: 1; min-width: 0; text-align: left; overflow: hidden; text-overflow: ellipsis; white-space: nowrap">{{name}}</span><span class="lbl" style="display: flex; color: ${T.muted}">${icon(upDown, 14)}</span></button>${menu(side)}</div>`

const stat = (label, hole) => `<div style="padding: 16px 20px; display: flex; flex-direction: column; gap: 4px"><span style="font-size: 12px; color: ${T.muted}">${label}</span><span style="font-size: 28px; line-height: 32px; font-weight: 600; color: ${T.text}; font-variant-numeric: tabular-nums">{{${hole}}}</span></div>`
const click = (kind, text, hole) => btn(kind, text).replace('type="button"', `type="button" onClick="{{${hole}}}"`)

const main = `${when('pastDue', alert('warn', 'Payment for CoreSuite is overdue', 'You can keep working as usual. To avoid losing access, please contact your CoreSuite provider.'))}
${pageHead({ title: 'Dashboard' })}
${card({ title: 'Workforce', pad: false, body: `<div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(160px, 1fr))">${stat('Active', 'active')}${stat('Onboarding', 'onboarding')}${stat('Offboarding', 'offboarding')}${stat('Not assigned to a site', 'unassigned')}</div>` })}
${when('working', card({ title: 'New site', body: `<div style="max-width: 420px; display: flex; flex-direction: column; align-items: flex-start; gap: 16px"><div style="width: 100%">${input('Site name', 'Wiri distribution centre')}</div>${click('primary', 'Create site', 'save')}<p style="margin: 0; font-size: 13px; color: ${T.muted}">Prototype note: access ended a moment ago. Saving shows what the user meets.</p></div>` }))}`

const blocked = when('closed', `<div style="min-height: 100vh; font-family: Inter, system-ui, sans-serif; font-size: 14px; line-height: 20px; color: ${T.text}; background: ${T.bg}">
<header style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 10px; min-height: 60px; box-sizing: border-box; padding: 8px 20px; border-bottom: 1px solid ${T.border}">
<span aria-hidden="true" style="width: 28px; height: 28px; border-radius: 7px; background: ${T.accent}; color: #FFFFFF; display: flex; align-items: center; justify-content: center; font-weight: 700; font-size: 13px">C</span>
<span style="font-weight: 600; font-size: 15px">CoreSuite</span>
<div style="margin-left: auto; display: flex; flex-wrap: wrap; align-items: center; gap: 8px">${when('several', switcher('right', 'width: 220px'))}${btn('ghost', 'Sign out', { ico: 'logout' })}</div>
</header>
<main style="max-width: 480px; margin: 0 auto; box-sizing: border-box; padding: 64px 16px 40px">
<section style="display: flex; flex-direction: column; align-items: flex-start; gap: 12px; padding: 24px; border: 1px solid ${T.border}; border-radius: ${T.r.card}; background: ${T.surface}">
<span style="width: 44px; height: 44px; border-radius: 999px; border: 1px solid ${T.neutral[2]}; background: ${T.neutral[1]}; color: ${T.neutral[0]}; display: flex; align-items: center; justify-content: center">${icon(lock, 22, 'currentColor', 2)}</span>
<h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; letter-spacing: -0.01em; overflow-wrap: anywhere">{{title}}</h1>
<p style="margin: 0; color: ${T.text2}">{{text}}</p>
${when('lost', `<p style="margin: 0; color: ${T.text2}">Anything you had not saved was lost.</p>`)}
${click('secondary', 'Check again', 'check')}
<p role="status" style="margin: 0; min-height: 20px; font-size: 13px; color: ${T.muted}">{{checkNote}}</p>
</section>
</main>
</div>`)

const company = when('several', `<div style="padding: 0 12px 8px">${switcher('left', 'width: 100%')}</div>`, true)

page({
  file: 'CompanyAccess.dc.html', title: 'Company access', active: 'dashboard', main, company, outside: blocked, h: 820,
  state: "{ menu: false, at: null, from: null, checks: 0, lost: false }",
  props: { state: { editor: 'enum', options: ['Several companies', 'Past due', 'Suspended', 'Expired', 'Access ends while working', 'One company', 'No company'], default: 'Several companies' } },
  vals: `const all = [
        { name: 'Harbour Crew', status: 'ok', n: [18, 6, 1, 3] },
        { name: 'Northside Labour', status: 'due', n: [42, 9, 2, 0] },
        { name: 'Summit Staffing', status: 'suspended', n: [7, 1, 0, 1] },
        { name: 'Coastal Hire', status: 'expired', n: [11, 0, 0, 2] }
      ];
      const start = this.props.state ?? 'Several companies';
      const fresh = s.from !== start;
      const first = { 'Past due': 1, 'Suspended': 2, 'Expired': 3 }[start] ?? 0;
      const at = fresh || s.at === null ? first : s.at;
      const checks = fresh ? 0 : s.checks, lost = !fresh && s.lost;
      const none = start === 'No company', several = !none && start !== 'One company';
      const status = lost ? 'suspended' : all[at].status;
      const noAccess = none || status === 'suspended' || status === 'expired';
      const name = all[at].name;
      const set = (next) => this.setState(Object.assign({ from: start, at, checks, lost, menu: false }, next));
      return {
        open: !noAccess, closed: noAccess, several, name, lost, pastDue: status === 'due',
        working: start === 'Access ends while working' && at === 0 && checks < 2,
        active: all[at].n[0], onboarding: all[at].n[1], offboarding: all[at].n[2], unassigned: all[at].n[3],
        menuOpen: s.menu, menuState: s.menu ? 'true' : 'false', switchLabel: 'Company: ' + name + '. Switch company',
        toggleMenu: () => this.setState({ menu: !s.menu }),
        companies: all.map((c, i) => ({ name: c.name, current: i === at, checked: i === at ? 'true' : 'false',
          blocked: (i === at && lost) || c.status === 'suspended' || c.status === 'expired', pick: () => set({ at: i, checks: 0, lost: false }) })),
        save: () => set({ lost: true, checks: 0 }),
        title: none ? 'You do not belong to a company yet.' : 'Access for ' + name + (status === 'expired' ? ' has expired' : ' is suspended'),
        text: none ? 'Ask the person who manages CoreSuite at your company to add you.'
          : 'Nobody at this company can use CoreSuite at the moment. Your data is kept. To restore access, please contact your CoreSuite provider.',
        checkNote: checks > 0 ? (none ? 'You have not been added yet. Checked just now.' : 'There is still no access. Checked just now.') : '',
        check: () => (lost && checks === 1 ? set({ lost: false, checks: 2 }) : set({ checks: checks + 1 }))
      };`,
})
