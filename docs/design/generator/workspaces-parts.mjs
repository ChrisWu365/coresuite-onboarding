// Slice 45: markup parts of the Workspaces board: the two shells (company workspace, platform console), the workspace menu
// at the top left, the account menu at the bottom, the pages without a shell and the prototype strip. Logic lives in
// screens-workspaces.mjs.
import { T, I, icon, btn, badge, avatar } from './build.mjs'
import { when, click } from './members-parts.mjs'

I.companies = I.sites
I.platform ??= '<path d="m12 3 9 5-9 5-9-5z"></path><path d="m3 13 9 5 9-5"></path><path d="m3 17 9 5 9-5"></path>'
const upDown = '<path d="m8 9 4-4 4 4"></path><path d="m8 15 4 4 4-4"></path>'
const tick = icon('<path d="M20 6 9 17l-5-5"></path>', 16, 'currentColor', 2.25)
const lock = '<rect x="5" y="11" width="14" height="10" rx="2"></rect><path d="M8 11V8a4 4 0 0 1 8 0v3"></path>'
const back = '<path d="M19 12H5"></path><path d="m11 18-6-6 6-6"></path>'
const base = `font-family: Inter, system-ui, sans-serif; font-size: 14px; line-height: 20px; color: ${T.text}; background: ${T.bg}`
const mark = `<span aria-hidden="true" style="width: 28px; height: 28px; flex: none; border-radius: 7px; background: ${T.accent}; color: #FFFFFF; display: flex; align-items: center; justify-content: center; font-weight: 700; font-size: 13px">C</span>`

// ---------- menus ----------
const menuBox = (label, place, body) => `<div role="menu" aria-label="${label}" style="position: absolute; z-index: 5; ${place}; width: 264px; box-sizing: border-box; padding: 4px; border: 1px solid ${T.border}; border-radius: ${T.r.card}; background: ${T.surface}; box-shadow: 0 8px 24px rgba(28, 36, 51, 0.12); display: flex; flex-direction: column">${body}</div>`
const itemStyle = `display: flex; align-items: center; gap: 8px; width: 100%; min-height: 36px; box-sizing: border-box; padding: 6px 8px; border: none; border-radius: ${T.r.control}; background: transparent; font: inherit; font-size: 14px; text-align: left; color: ${T.text}; cursor: pointer`
const item = (ico, label, hole, color = T.text) => `<button class="btn-ghost" type="button" role="menuitem" onClick="{{${hole}}}" style="${itemStyle}; color: ${color}"><span style="display: flex; color: ${color === T.text ? T.muted : color}">${icon(ico)}</span>${label}</button>`
const line = `<div role="separator" style="height: 1px; margin: 4px 0; background: ${T.border}"></div>`
const slot = (hole) => `<span style="width: 16px; flex: none; display: flex; color: ${T.accent}"><sc-if value="{{${hole}}}" hint-placeholder-val="{{ false }}">${tick}</sc-if></span>`

// One menu in every place: the companies of the user, then Platform Admin for an account with the platform right (AC-45.8 to 45.10).
const spaces = (place) => when('mCo', menuBox('Workspaces', place, `${when('hasCos', `<div style="padding: 6px 8px 4px; font-size: 12px; font-weight: 600; color: ${T.muted}">Your companies</div>
<sc-for list="{{companies}}" as="c" hint-placeholder-count="4"><button class="btn-ghost" type="button" role="menuitemradio" aria-checked="{{c.checked}}" onClick="{{c.pick}}" style="${itemStyle}">${slot('c.current')}<span style="flex: 1; min-width: 0; overflow-wrap: anywhere">{{c.name}}</span><sc-if value="{{c.blocked}}" hint-placeholder-val="{{ false }}"><span style="font-size: 12px; color: ${T.muted}; white-space: nowrap">No access</span></sc-if></button></sc-for>`, true)}
${when('noCos', `<p style="margin: 0; padding: 8px; font-size: 13px; color: ${T.muted}">You do not belong to a company.</p>`)}
${when('plat', `${line}<button class="btn-ghost" type="button" role="menuitemradio" aria-checked="{{inConsoleText}}" onClick="{{toConsole}}" style="${itemStyle}">${slot('inConsole')}<span style="display: flex; color: ${T.muted}">${icon(I.platform)}</span>Platform Admin</button>`, true)}`))
const trigger = (ico, name, place) => `<div style="position: relative"><button class="btn-secondary" type="button" aria-haspopup="menu" aria-expanded="{{mCoText}}" aria-label="Workspace: ${name}. Switch workspace" title="${name}" onClick="{{toggleCo}}" style="display: flex; align-items: center; justify-content: center; gap: 8px; width: 100%; height: 36px; box-sizing: border-box; padding: 0 10px; border: 1px solid ${T.border}; border-radius: ${T.r.control}; background: ${T.surface}; font: inherit; font-size: 13px; font-weight: 600; color: ${T.text}; cursor: pointer"><span style="display: flex; color: ${T.muted}">${icon(ico)}</span><span class="lbl" style="flex: 1; min-width: 0; text-align: left; overflow: hidden; text-overflow: ellipsis; white-space: nowrap">${name}</span><span class="lbl" style="display: flex; color: ${T.muted}">${icon(upDown, 14)}</span></button>${spaces(place)}</div>`

// The account menu opens upwards from the bottom of the sidebar (AC-45.13, AC-45.14).
const account = (role, leave) => `<div style="position: relative; padding: 8px 12px 12px; border-top: 1px solid ${T.border}">${when('mAc', menuBox('Account', 'bottom: 64px; left: 12px', `<div style="padding: 6px 8px 8px; font-size: 12px; color: ${T.muted}">Signed in as<div style="font-size: 13px; font-weight: 600; color: ${T.text}; overflow-wrap: anywhere">hr.admin@example.co.nz</div>${role}</div>${line}${item(I.hs, 'Account security', 'toSecurity')}${leave ? item(I.leave, 'Leave company', 'openLeave') : ''}${line}${item(I.logout, 'Sign out', 'signOut')}`))}
<button class="btn-ghost" type="button" aria-haspopup="menu" aria-expanded="{{mAcText}}" aria-label="Account: hr.admin@example.co.nz" title="Account" onClick="{{toggleAc}}" style="display: flex; align-items: center; justify-content: center; gap: 10px; width: 100%; min-height: 44px; box-sizing: border-box; padding: 4px; border: none; border-radius: ${T.r.control}; background: transparent; font: inherit; text-align: left; color: ${T.text}; cursor: pointer">${avatar('HA', 32)}<span class="lbl" style="flex: 1; min-width: 0"><span style="display: block; font-size: 13px; font-weight: 600; white-space: nowrap; overflow: hidden; text-overflow: ellipsis">hr.admin@example.co.nz</span><span style="display: block; font-size: 12px; color: ${T.muted}">${role}</span></span><span class="lbl" style="display: flex; color: ${T.muted}">${icon(upDown, 14)}</span></button></div>`

// ---------- sidebars ----------
const nav = [
  ['Overview', [['dashboard', 'Dashboard']]],
  ['People', [['candidates', 'Candidates', '3', 'warn'], ['employees', 'Employees'], ['sites', 'Sites']]],
  ['Documents & templates', [['contracts', 'Contract templates'], ['hs', 'H&S documents'], ['templates', 'Email templates']]],
  ['Settings', [['members', 'Members'], ['outbox', 'Email log', '1', 'warn']]],
]
const entry = ([key, label, n, tone], on) => `<a href="#" title="${label}" onClick="{{go.${key}}}"${on ? ' aria-current="page"' : ''} style="display: flex; align-items: center; gap: 10px; height: 36px; padding: 0 10px; border-radius: ${T.r.control}; font-size: 14px; font-weight: ${on ? 600 : 500}; color: ${on ? T.text : T.text2}${on ? `; background: ${T.surface}; box-shadow: 0 0 0 1px ${T.border}` : ''}">${icon(I[key], 16, on ? T.accent : 'currentColor')}<span class="lbl">${label}</span>${n ? `<span class="lbl" style="margin-left: auto; min-width: 20px; height: 20px; padding: 0 6px; box-sizing: border-box; border-radius: 999px; background: ${T[tone][1]}; border: 1px solid ${T[tone][2]}; color: ${T[tone][0]}; font-size: 11px; font-weight: 600; display: flex; align-items: center; justify-content: center">${n}</span>` : ''}</a>`
const group = (title, items) => `<div style="display: flex; flex-direction: column; gap: 2px">${title ? `<div class="lbl" style="padding: 0 10px 4px; font-size: 12px; font-weight: 600; color: ${T.muted}">${title}</div>` : ''}${items}</div>`
const aside = (label, top, items, foot, tag = '') => `<aside style="flex: 1 1 236px; max-width: 100%; box-sizing: border-box; display: flex; flex-direction: column; background: ${T.bg}; border-right: 1px solid ${T.border}">
<div class="brand" style="height: 60px; display: flex; align-items: center; gap: 10px; padding: 0 12px 0 20px"><span class="lbl">${mark}</span><span class="lbl" style="font-weight: 600; font-size: 15px">CoreSuite</span>${tag}<button type="button" onClick="{{toggleNav}}" aria-label="{{navLabel}}" title="{{navLabel}}" style="margin-left: auto; width: 36px; height: 36px; border: none; background: transparent; border-radius: ${T.r.control}; color: ${T.muted}; display: flex; align-items: center; justify-content: center; cursor: pointer">${icon(I.panel)}</button></div>
<div style="padding: 0 12px 8px">${top}</div>
<nav class="nav" aria-label="${label}" style="flex: 1; display: flex; flex-direction: column; gap: 18px; padding: 8px 12px">${items}</nav>${foot}</aside>`

// Without a choice to make the name is plain text, not a menu (AC-45.7).
const plainName = `<div title="{{name}}" style="display: flex; align-items: center; gap: 8px; height: 36px; padding: 0 10px; font-size: 13px; font-weight: 600"><span style="display: flex; color: ${T.muted}">${icon(I.sites)}</span><span class="lbl" style="min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap">{{name}}</span></div>`
export const companySide = aside('Main', `${when('canSwitch', trigger(I.sites, '{{name}}', 'top: 44px; left: 0'), true)}${when('plain', plainName)}`,
  nav.map(([title, items]) => group(title, items.map((i) => when(`on.${i[0]}`, entry(i, true), i[0] === 'dashboard') + when(`offNav.${i[0]}`, entry(i, false), i[0] !== 'dashboard')).join(''))).join(''),
  account('{{role}}', true))
const backLink = when('hasCos', `<a href="#" title="Back to {{name}}" onClick="{{toCompany}}" style="display: flex; align-items: center; gap: 10px; height: 36px; padding: 0 10px; margin-top: 4px; font-size: 13px; font-weight: 500; color: ${T.text2}">${icon(back)}<span class="lbl" style="min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap">Back to {{name}}</span></a>`, true)
const consoleSide = aside('Platform', trigger(I.platform, 'Platform Admin', 'top: 44px; left: 0') + backLink, group('', entry(['companies', 'Companies'], true)), account('Platform administrator', false), `<span class="lbl">${badge('info', 'Platform', false)}</span>`)

const shell = (side, main) => `<div class="{{shellClass}}" style="min-height: 100vh; display: flex; flex-wrap: wrap; ${base}">${side}<main style="flex: 999 1 560px; min-width: 0; box-sizing: border-box; padding: 24px 32px 120px"><div style="max-width: 1240px; margin: 0 auto; display: flex; flex-direction: column; gap: 20px">${main}</div></main></div>`
export const companyShell = (main) => when('vApp', shell(companySide, main), true)
export const consoleShell = (main) => when('vConsole', shell(consoleSide, main))

// ---------- phone: the bar and its drawer hold the same sidebar (AC-45.15) ----------
export const phone = (main) => when('vPhone', `<div style="min-height: 100vh; box-sizing: border-box; padding: 24px 16px 120px; display: flex; ${base}"><div style="position: relative; width: 390px; max-width: 100%; height: 780px; overflow: hidden; border: 1px solid ${T.borderStrong}; border-radius: 16px; background: ${T.bg}"><div style="display: flex; align-items: center; gap: 8px; height: 56px; padding: 0 12px; border-bottom: 1px solid ${T.border}"><button type="button" aria-label="Open menu" onClick="{{openDrawer}}" style="width: 44px; height: 44px; border: none; background: transparent; color: ${T.muted}; cursor: pointer">${icon('<path d="M4 6h16M4 12h16M4 18h16"></path>', 18)}</button><span style="font-weight: 600; font-size: 15px">CoreSuite</span></div><div style="padding: 20px 16px">${main}</div>
${when('drawer', `<div style="position: absolute; inset: 0; z-index: 4; display: flex; background: rgba(28, 36, 51, 0.32)"><div role="dialog" aria-modal="true" aria-label="Menu" style="width: 300px; display: flex">${companySide.replace('onClick="{{toggleNav}}" aria-label="{{navLabel}}" title="{{navLabel}}"', 'onClick="{{closeDrawer}}" aria-label="Close menu" title="Close menu"')}</div><button type="button" aria-label="Close menu" onClick="{{closeDrawer}}" style="flex: 1; border: none; background: transparent; cursor: pointer"></button></div>`, true)}</div></div>`)

// ---------- pages without a shell ----------
const round = `<span aria-hidden="true" style="width: 44px; height: 44px; border-radius: 999px; border: 1px solid ${T.neutral[2]}; background: ${T.neutral[1]}; color: ${T.neutral[0]}; display: flex; align-items: center; justify-content: center">${icon(lock, 22, 'currentColor', 2)}</span>`
const title = (t) => `<h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; letter-spacing: -0.01em; overflow-wrap: anywhere">${t}</h1>`
export const boxed = (t, body) => `<section style="width: 100%; max-width: 480px; box-sizing: border-box; margin: 40px auto; display: flex; flex-direction: column; align-items: flex-start; gap: 12px; padding: 24px; border: 1px solid ${T.border}; border-radius: ${T.r.card}; background: ${T.surface}">${round}${title(t)}${body}</section>`
export const text = (t) => `<p style="margin: 0; color: ${T.text2}">${t}</p>`
const header = (right) => `<header style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 10px; min-height: 60px; box-sizing: border-box; padding: 8px 20px; border-bottom: 1px solid ${T.border}">${mark}<span style="font-weight: 600; font-size: 15px">CoreSuite</span><div style="margin-left: auto; display: flex; flex-wrap: wrap; align-items: center; gap: 8px">${right}</div></header>`
const signOut = click('ghost', 'Sign out', 'signOut', { ico: 'logout' })
const bare = (hole, head, body) => when(hole, `<div style="min-height: 100vh; ${base}">${head}<main style="padding: 24px 16px 120px">${body}</main></div>`)
// AC-45.12: the way to the console is on the card itself, not only in the menu.
export const blocked = bare('vBlocked', header(`${when('headMenu', `<div style="width: 220px">${trigger(I.sites, '{{headName}}', 'top: 44px; right: 0')}</div>`, true)}${signOut}`),
  boxed('{{bTitle}}', `${text('{{bText}}')}${when('bLost', text('Anything you had not saved was lost.'))}<div style="display: flex; flex-wrap: wrap; gap: 8px">${when('bCheck', click('secondary', 'Check again', 'check'), true)}${when('plat', click('secondary', 'Open Platform Admin', 'toConsole', { ico: 'platform' }), true)}</div><p role="status" style="margin: 0; min-height: 20px; font-size: 13px; color: ${T.muted}">{{checkNote}}</p>`))
export const refused = bare('vRefused', header(signOut), boxed('You do not have access to this page.', `${text('The platform pages are for the operator of CoreSuite.')}${click('secondary', 'Go to CoreSuite', 'toCompany')}`))
export { header, bare }

// ---------- prototype strip ----------
const pick = (list) => `<sc-for list="{{${list}}}" as="o" hint-placeholder-count="3"><button type="button" aria-pressed="{{o.on}}" onClick="{{o.pick}}" style="height: 26px; padding: 0 9px; border: 1px solid {{o.line}}; border-radius: ${T.r.pill}; background: {{o.fill}}; color: {{o.ink}}; font: inherit; font-size: 12px; font-weight: 500; cursor: pointer">{{o.label}}</button></sc-for>`
const try1 = (label, hole) => `<button type="button" onClick="{{${hole}}}" style="height: 26px; padding: 0 9px; border: 1px solid ${T.borderStrong}; border-radius: ${T.r.control}; background: ${T.surface}; color: ${T.text}; font: inherit; font-size: 12px; font-weight: 500; cursor: pointer">${label}</button>`
export const strip = `<div style="position: fixed; z-index: 30; right: 16px; bottom: 16px; width: 640px; max-width: calc(100% - 32px); box-sizing: border-box; display: flex; flex-direction: column; gap: 6px; padding: 10px 12px; border: 1px dashed ${T.borderStrong}; border-radius: ${T.r.card}; background: ${T.surface}; font-family: Inter, system-ui, sans-serif; font-size: 12px; line-height: 16px; color: ${T.muted}">
<div style="display: flex; flex-wrap: wrap; gap: 4px 8px"><span style="font-weight: 600">Prototype only. Address:</span><span data-url style="font-weight: 600; color: ${T.text}; overflow-wrap: anywhere">{{url}}</span></div>
<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 6px"><span>Companies</span>${pick('coOpts')}<span style="margin-left: 8px">Platform right</span>${pick('platOpts')}</div>
<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 6px"><span>Open</span>${try1('Employee link, signed out', 'tryDeep')}${try1('Old bookmark', 'tryOld')}${try1('Old /apply link', 'tryApply')}${try1('/platform', 'tryPlatform')}${try1('Unknown page', 'tryUnknown')}</div></div>`
