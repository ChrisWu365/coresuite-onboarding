// Generates every artboard from one set of tokens and component helpers, so the screens cannot drift apart.
import { writeFileSync } from 'node:fs'
import { join } from 'node:path'

const OUT = process.argv[2]

// ---------- tokens ----------
const T = {
  bg: '#F6F5F2', surface: '#FFFFFF', subtle: '#FAFAF8', hover: '#EDEBE6',
  border: '#E6E4DF', borderStrong: '#D4D1CA',
  text: '#1C2433', text2: '#4A5361', muted: '#5E6673',
  accent: '#4338CA', accentHover: '#3730A3', accentSoft: '#EEF2FF',
  ok: ['#15803D', '#F0FDF4', '#BBF7D0'], warn: ['#B45309', '#FFFBEB', '#FDE68A'],
  bad: ['#B91C1C', '#FEF2F2', '#FECACA'], info: ['#1D4ED8', '#EFF6FF', '#BFDBFE'], neutral: ['#4A5361', '#F1F0EC', '#E6E4DF'],
  r: { control: '6px', card: '10px', pill: '999px' },
}
const font = 'Inter, system-ui, sans-serif'

// ---------- components ----------
const esc = (s) => String(s).replace(/&(?!amp;|lt;|gt;|#)/g, '&amp;')
const icon = (body, size = 16, stroke = 'currentColor', w = 1.75) =>
  `<svg aria-hidden="true" width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="${stroke}" stroke-width="${w}" stroke-linecap="round" stroke-linejoin="round">${body}</svg>`
const I = {
  dashboard: '<rect x="3" y="3" width="7" height="9" rx="1"></rect><rect x="14" y="3" width="7" height="5" rx="1"></rect><rect x="14" y="12" width="7" height="9" rx="1"></rect><rect x="3" y="16" width="7" height="5" rx="1"></rect>',
  candidates: '<circle cx="9" cy="8" r="4"></circle><path d="M2 21v-1a6 6 0 0 1 12 0v1"></path><path d="M16 4a4 4 0 0 1 0 8"></path><path d="M22 21v-1a6 6 0 0 0-4-5.6"></path>',
  employees: '<circle cx="9" cy="8" r="4"></circle><path d="M2 21v-1a6 6 0 0 1 12 0v1"></path><path d="m16 11 2 2 4-4"></path>',
  contracts: '<path d="M14 3H6a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V9z"></path><path d="M14 3v6h6"></path><path d="M8 17c1.5-2 3-2 4 0s2.5 1 4-1"></path>',
  hs: '<path d="M12 3 4 6v6c0 5 3.5 8 8 9 4.5-1 8-4 8-9V6z"></path><path d="m9 12 2 2 4-4"></path>',
  outbox: '<rect x="3" y="5" width="18" height="14" rx="2"></rect><path d="m3 7 9 6 9-6"></path>',
  templates: '<path d="M14 3H6a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V9z"></path><path d="M14 3v6h6"></path><path d="M8 13h8M8 17h5"></path>',
  sites: '<rect x="4" y="3" width="16" height="18" rx="1"></rect><path d="M9 7h1M14 7h1M9 11h1M14 11h1M9 15h1M14 15h1M10 21v-3h4v3"></path>',
  panel: '<rect x="3" y="4" width="18" height="16" rx="2"></rect><path d="M9 4v16"></path>',
  logout: '<path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"></path><path d="m16 17 5-5-5-5"></path><path d="M21 12H9"></path>',
  search: '<circle cx="11" cy="11" r="7"></circle><path d="m20 20-3.5-3.5"></path>',
  chevron: '<path d="m9 18 6-6-6-6"></path>',
  alert: '<path d="M12 3 2 20h20z"></path><path d="M12 10v4M12 17h.01"></path>',
  infoI: '<circle cx="12" cy="12" r="9"></circle><path d="M12 11v5M12 8h.01"></path>',
  plus: '<path d="M12 5v14M5 12h14"></path>',
  phone: '<path d="M5 4h4l2 5-2.5 1.5a11 11 0 0 0 5 5L15 13l5 2v4a2 2 0 0 1-2 2A16 16 0 0 1 3 6a2 2 0 0 1 2-2"></path>',
  mail: '<rect x="3" y="5" width="18" height="14" rx="2"></rect><path d="m3 7 9 6 9-6"></path>',
  pin: '<path d="M12 21s-7-6-7-11a7 7 0 0 1 14 0c0 5-7 11-7 11z"></path><circle cx="12" cy="10" r="2.5"></circle>',
  members: '<circle cx="9" cy="8" r="4"></circle><path d="M2 21v-1a6 6 0 0 1 12 0v1"></path><path d="M19 8v6M16 11h6"></path>',
  leave: '<path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"></path><path d="m17 8 4 4-4 4"></path><path d="M21 12H10"></path>',
  inbox: '<path d="M3 13h5l2 3h4l2-3h5"></path><path d="M5 5h14l2 8v6H3v-6z"></path>',
}

const badge = (kind, text, dot = true) => {
  const [fg, bg, bd] = T[kind]
  return `<span style="display: inline-flex; align-items: center; gap: 6px; height: 22px; padding: 0 8px; border: 1px solid ${bd}; border-radius: ${T.r.pill}; background: ${bg}; color: ${fg}; font-size: 12px; font-weight: 500; white-space: nowrap">${dot ? `<span style="width: 6px; height: 6px; border-radius: 999px; background: currentColor"></span>` : ''}${esc(text)}</span>`
}
const chip = (text) => `<span style="display: inline-flex; align-items: center; height: 22px; padding: 0 8px; border-radius: ${T.r.control}; background: #F1F0EC; color: ${T.text2}; font-size: 12px; font-weight: 500">${esc(text)}</span>`
const btnStyle = {
  primary: `border: 1px solid ${T.accent}; background: ${T.accent}; color: #FFFFFF`,
  secondary: `border: 1px solid ${T.borderStrong}; background: ${T.surface}; color: ${T.text}`,
  ghost: `border: 1px solid transparent; background: transparent; color: ${T.text2}`,
  danger: `border: 1px solid ${T.bad[2]}; background: ${T.surface}; color: ${T.bad[0]}`,
}
const btn = (kind, text, { size = 'md', ico, href, label } = {}) => {
  const h = size === 'sm' ? 32 : 36
  const style = `display: inline-flex; align-items: center; justify-content: center; gap: 6px; height: ${h}px; padding: 0 ${size === 'sm' ? 10 : 14}px; border-radius: ${T.r.control}; font: inherit; font-size: ${size === 'sm' ? 13 : 14}px; font-weight: 500; text-decoration: none; white-space: nowrap; cursor: pointer; ${btnStyle[kind]}`
  const inner = `${ico ? icon(I[ico]) : ''}${esc(text)}`
  return href
    ? `<a class="btn-${kind}" href="${href}" style="${style}">${inner}</a>`
    : `<button class="btn-${kind}" type="button"${label ? ` aria-label="${label}"` : ''} style="${style}">${inner}</button>`
}
const h2 = (text) => `<h2 style="margin: 0; font-size: 15px; line-height: 22px; font-weight: 600; color: ${T.text}">${esc(text)}</h2>`
const card = ({ title, aside = '', body, pad = true, id }) => `<section${id ? ` id="${id}"` : ''} style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; overflow: hidden">
${title ? `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; min-height: 52px; box-sizing: border-box; padding: 10px 20px; border-bottom: 1px solid ${T.border}">${h2(title)}${aside ? `<div style="margin-left: auto; display: flex; flex-wrap: wrap; align-items: center; gap: 8px">${aside}</div>` : ''}</div>` : ''}
${pad ? `<div style="padding: 16px 20px">${body}</div>` : body}
</section>`
// Label above value: the value carries the weight, the label recedes.
const field = (label, value) => `<div style="display: flex; flex-direction: column; gap: 2px; min-width: 0"><dt style="font-size: 12px; line-height: 16px; color: ${T.muted}">${esc(label)}</dt><dd style="margin: 0; font-size: 14px; line-height: 20px; font-weight: 500; color: ${T.text}; overflow-wrap: anywhere">${value}</dd></div>`
// Label beside value, for compact side panels.
const row = (label, value) => `<div style="display: flex; gap: 12px; padding: 8px 0; border-top: 1px solid #F1F0EC"><dt style="flex: 0 0 112px; font-size: 13px; line-height: 20px; color: ${T.muted}">${esc(label)}</dt><dd style="margin: 0; flex: 1; min-width: 0; font-size: 14px; line-height: 20px; font-weight: 500; color: ${T.text}; overflow-wrap: anywhere">${value}</dd></div>`
const table = (cols, rows, minW = 640) => `<div style="overflow-x: auto"><table class="t" style="width: 100%; min-width: ${minW}px; font-size: 14px; text-align: left">
<thead><tr>${cols.map(([name, w, align], i) => `<th scope="col" style="width: ${w}%; padding: 8px ${i === 0 ? 20 : 12}px 8px ${i === 0 ? 20 : 12}px; font-size: 12px; font-weight: 500; color: ${T.muted}; background: ${T.subtle}; border-bottom: 1px solid ${T.border}${align ? `; text-align: ${align}` : ''}">${name}</th>`).join('')}</tr></thead>
<tbody>${rows.map((r) => `<tr>${r.map((c, i) => {
    const align = cols[i][2] ? `; text-align: ${cols[i][2]}` : ''
    const pad = `padding: 10px ${i === r.length - 1 ? 20 : 12}px 10px ${i === 0 ? 20 : 12}px`
    return i === 0
      ? `<th scope="row" style="${pad}; font-weight: 500; color: ${T.text}; border-bottom: 1px solid #F1F0EC${align}">${c}</th>`
      : `<td style="${pad}; color: ${T.text2}; border-bottom: 1px solid #F1F0EC${align}">${c}</td>`
  }).join('')}</tr>`).join('\n')}</tbody></table></div>`
const alert = (kind, title, text, action = '') => {
  const [fg, bg, bd] = T[kind]
  return `<div role="${kind === 'bad' ? 'alert' : 'status'}" style="display: flex; flex-wrap: wrap; align-items: center; gap: 12px; padding: 12px 16px; border: 1px solid ${bd}; border-radius: ${T.r.card}; background: ${bg}">
<span style="color: ${fg}; display: flex">${icon(kind === 'info' ? I.infoI : I.alert, 18, 'currentColor', 2)}</span>
<div style="flex: 1 1 280px; min-width: 0"><div style="font-weight: 600; color: ${T.text}">${esc(title)}</div><div style="font-size: 13px; color: ${T.text2}">${text}</div></div>${action}</div>`
}
const empty = (title, text, action = '') => `<div style="display: flex; flex-direction: column; align-items: center; gap: 8px; padding: 32px 24px; text-align: center">
<span style="width: 40px; height: 40px; border-radius: 999px; background: #F1F0EC; color: ${T.muted}; display: flex; align-items: center; justify-content: center">${icon(I.inbox, 20)}</span>
<div style="font-weight: 600; color: ${T.text}">${esc(title)}</div><div style="max-width: 320px; font-size: 13px; color: ${T.muted}">${esc(text)}</div>${action}</div>`
const avatar = (initials, size = 32) => `<span style="width: ${size}px; height: ${size}px; flex: none; border-radius: 999px; background: ${T.accentSoft}; color: ${T.accent}; display: inline-flex; align-items: center; justify-content: center; font-size: ${Math.round(size * 0.36)}px; font-weight: 600">${initials}</span>`
const link = (text, href = '#') => `<a href="${href}" style="font-weight: 500">${esc(text)}</a>`
const dim = (text) => `<span style="color: ${T.muted}; font-weight: 400">${esc(text)}</span>`

// ---------- shell ----------
const groups = [
  [null, [['dashboard', 'Dashboard', 'Dashboard.dc.html']]],
  // Slice 47: grouped by the daily work.
  ['People', [['candidates', 'Candidates', 'Candidates.dc.html', ['3', 'warn']], ['employees', 'Employees', 'Main.dc.html'], ['sites', 'Sites', 'Sites.dc.html']]],
  ['Documents & templates', [['contracts', 'Contract templates', 'ContractTemplates.dc.html'], ['hs', 'H&S documents', 'HsDocuments.dc.html'], ['templates', 'Email templates', 'EmailTemplates.dc.html']]],
  ['Settings', [['outbox', 'Email log', 'EmailOutbox.dc.html', ['1', 'bad']]]],
]
// `company` (slice 37): the company switcher under the brand row; empty for a user with one company.
// `navIf` (slice 31): item key -> hole; the item shows only while the hole is true. `role`: the line under the user's email.
// `extra` (slice 33): { nav: [group title, item] } adds a navigation item; { user: html } adds a row above the user panel.
const sidebar = (active, company = '', navIf = {}, role = 'HR admin', extra = {}) => `<aside style="flex: 1 1 236px; max-width: 100%; box-sizing: border-box; display: flex; flex-direction: column; background: ${T.bg}; border-right: 1px solid ${T.border}">
<div class="brand" style="height: 60px; display: flex; align-items: center; gap: 10px; padding: 0 12px 0 20px">
<span class="lbl" style="width: 28px; height: 28px; border-radius: 7px; background: ${T.accent}; color: #FFFFFF; display: flex; align-items: center; justify-content: center; font-weight: 700; font-size: 13px">C</span>
<span class="lbl" style="font-weight: 600; font-size: 15px; color: ${T.text}">CoreSuite</span>
<button type="button" onClick="{{toggleNav}}" aria-label="{{navLabel}}" title="{{navLabel}}" style="margin-left: auto; width: 36px; height: 36px; border: none; background: transparent; border-radius: ${T.r.control}; color: ${T.muted}; display: flex; align-items: center; justify-content: center; cursor: pointer">${icon(I.panel)}</button>
</div>${company}
<nav class="nav" aria-label="Main" style="flex: 1; display: flex; flex-direction: column; gap: 18px; padding: 8px 12px">
${groups.map(([title, items0]) => {
  const items = extra.nav && extra.nav[0] === title ? [...items0, extra.nav[1]] : items0
  return `<div style="display: flex; flex-direction: column; gap: 2px">
${title ? `<div class="lbl" style="padding: 0 10px 4px; font-size: 12px; font-weight: 600; color: ${T.muted}">${title}</div>` : ''}
${items.map(([key, label, href, count]) => {
    const on = key === active
    const item = `<a href="${href}" title="${label}"${on ? ' aria-current="page"' : ''} style="display: flex; align-items: center; gap: 10px; height: 36px; padding: 0 10px; border-radius: ${T.r.control}; font-size: 14px; font-weight: ${on ? 600 : 500}; color: ${on ? T.text : T.text2}${on ? `; background: ${T.surface}; box-shadow: 0 0 0 1px ${T.border}` : ''}">${icon(I[key], 16, on ? T.accent : 'currentColor')}<span class="lbl">${esc(label)}</span>${count ? `<span class="lbl" style="margin-left: auto; min-width: 20px; height: 20px; padding: 0 6px; box-sizing: border-box; border-radius: 999px; background: ${T[count[1]][1]}; border: 1px solid ${T[count[1]][2]}; color: ${T[count[1]][0]}; font-size: 11px; font-weight: 600; display: flex; align-items: center; justify-content: center">${count[0]}</span>` : ''}</a>`
    return navIf[key] ? `<sc-if value="{{${navIf[key]}}}" hint-placeholder-val="{{ true }}">${item}</sc-if>` : item
  }).join('\n')}
</div>`}).join('\n')}
</nav>
${extra.user || ''}<div class="user" style="display: flex; align-items: center; gap: 10px; padding: 12px 12px 12px 16px; ${extra.user ? '' : `border-top: 1px solid ${T.border}`}">
<span class="lbl">${avatar('HA', 32)}</span>
<div class="lbl" style="flex: 1; min-width: 0"><div style="font-size: 13px; font-weight: 600; color: ${T.text}; white-space: nowrap; overflow: hidden; text-overflow: ellipsis">hr.admin@example.co.nz</div><div style="font-size: 12px; color: ${T.muted}">${role}</div></div>
<button type="button" aria-label="Sign out" title="Sign out" style="width: 36px; height: 36px; flex: none; border: none; background: transparent; border-radius: ${T.r.control}; color: ${T.muted}; display: flex; align-items: center; justify-content: center; cursor: pointer">${icon(I.logout)}</button>
</div>
</aside>`

const pageHead = ({ crumbs = [], title, meta = '', actions = '' }) => `<div style="display: flex; flex-direction: column; gap: 6px">
${crumbs.length ? `<nav aria-label="Breadcrumb" style="display: flex; align-items: center; gap: 6px; font-size: 13px; color: ${T.muted}">${crumbs.map(([t, h]) => h ? `<a href="${h}" style="color: ${T.muted}">${t}</a>` : `<span>${t}</span>`).join(`<span aria-hidden="true">/</span>`)}</nav>` : ''}
<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 12px"><h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; letter-spacing: -0.01em; color: ${T.text}">${title}</h1>${meta}${actions ? `<div style="margin-left: auto; display: flex; flex-wrap: wrap; gap: 8px">${actions}</div>` : ''}</div>
</div>`

const css = `body{margin:0;background:${T.bg}}
a{color:${T.accent};text-decoration:none}a:hover{color:${T.accentHover};text-decoration:underline}
.nav a:hover{background:${T.hover};text-decoration:none}.nav a[aria-current]:hover{background:${T.surface}}
.btn-primary:hover{background:${T.accentHover}!important;text-decoration:none}.btn-secondary:hover,.btn-danger:hover{background:${T.subtle}!important;text-decoration:none}.btn-ghost:hover{background:#F1F0EC!important}
button:focus-visible,a:focus-visible,input:focus-visible,select:focus-visible{outline:2px solid ${T.accent};outline-offset:2px}
.t{border-collapse:separate;border-spacing:0;overflow:clip}.t tbody tr:hover>*{background:${T.subtle}}.t tbody tr:last-child>*{border-bottom:none}
.task{color:${T.text}}.task:hover{background:${T.subtle};text-decoration:none;color:${T.text}}
.t a.name{color:${T.text}}.t a.name:hover{color:${T.accent}}
.nav-c aside{flex:0 0 64px!important}.nav-c .lbl{display:none!important}.nav-c .nav{padding:8px!important}.nav-c .nav a{justify-content:center;padding:0!important}.nav-c .brand,.nav-c .user{justify-content:center;padding:0 8px!important}.nav-c .brand button{margin:0!important}`

// `outside` (slice 37): what replaces the whole shell while the hole `open` is false (the blocked page).
// `bare` (slice 45): the whole body, for a board that draws its own shells instead of the sidebar above.
const page = ({ file, title, active, main, h, state = '{}', vals = '', methods = '', props = {}, company = '', outside = '', navIf, role, extra, bare = '' }) => {
  const doc = `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>${title}</title>
<script src="./support.js"></script>
</head>
<body>
<x-dc>
<helmet>
<link rel="preconnect" href="https://fonts.googleapis.com">
<link href="https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&amp;display=swap" rel="stylesheet">
<style>
${css}
</style>
</helmet>
${bare || `${outside ? '<sc-if value="{{open}}" hint-placeholder-val="{{ true }}">' : ''}<div class="{{shellClass}}" style="min-height: 100vh; display: flex; flex-wrap: wrap; font-family: ${font}; font-size: 14px; line-height: 20px; color: ${T.text}; background: ${T.bg}">
${sidebar(active, company, navIf, role, extra)}
<main style="flex: 999 1 560px; min-width: 0; box-sizing: border-box; padding: 24px 32px 40px">
<div style="max-width: 1240px; margin: 0 auto; display: flex; flex-direction: column; gap: 20px">
${main}
</div>
</main>
</div>${outside ? `</sc-if>\n${outside}` : ''}`}
</x-dc>
<script type="text/x-dc" data-dc-script data-props='${JSON.stringify({ ...props, $preview: { width: 1440, height: h } })}'>
class Component extends DCLogic {
  constructor(props) { super(props); this.state = Object.assign({ nav: false }, ${state}); }
${methods}
  renderVals() {
    const s = this.state;
    return Object.assign({
      shellClass: s.nav ? 'nav-c' : '',
      navLabel: s.nav ? 'Expand menu' : 'Collapse menu',
      lb: '{{', rb: '}}',
      toggleNav: () => this.setState({ nav: !s.nav })
    }, (() => { ${vals || 'return {};'} })());
  }
}
</script>
</body>
</html>
`
  writeFileSync(join(OUT, file), doc)
  console.log(file, doc.length)
}

export { T, I, icon, badge, chip, btn, h2, card, field, row, table, alert, empty, avatar, link, dim, pageHead, page, esc }

// ---------- additions for the remaining screens ----------
// Static tabs (filters whose rows are written out): the first tab is selected.
const tabsStatic = (items, active = 0) => `<div role="group" aria-label="Filter by status" style="display: flex; flex-wrap: wrap; gap: 2px">${items.map(([label, n, kind], i) => `<button type="button" aria-pressed="${i === active}" style="display: flex; align-items: center; gap: 6px; height: 48px; padding: 0 10px; border: none; background: transparent; font: inherit; font-size: 14px; cursor: pointer; margin-bottom: -1px; ${i === active ? `color: ${T.text}; font-weight: 600; border-bottom: 2px solid ${T.accent}` : `color: ${T.text2}; font-weight: 500; border-bottom: 2px solid transparent`}">${esc(label)}${n === undefined ? '' : kind ? `<span style="min-width: 18px; height: 18px; padding: 0 5px; box-sizing: border-box; border-radius: 999px; background: ${T[kind][1]}; border: 1px solid ${T[kind][2]}; color: ${T[kind][0]}; font-size: 11px; font-weight: 600; display: flex; align-items: center; justify-content: center">${n}</span>` : `<span style="font-size: 12px; font-weight: 500; color: ${T.muted}; font-variant-numeric: tabular-nums">${n}</span>`}</button>`).join('')}</div>`
const listCard = (toolbarLeft, toolbarRight, body) => `<section style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: ${T.r.card}; overflow: hidden">
<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; padding: 0 16px 0 12px; border-bottom: 1px solid ${T.border}; min-height: 48px">${toolbarLeft}<div style="margin-left: auto; display: flex; flex-wrap: wrap; align-items: center; gap: 8px; padding: 8px 0">${toolbarRight}</div></div>
${body}</section>`
const searchBox = (label, placeholder, w = 260) => `<label style="display: flex; align-items: center; gap: 8px; height: 36px; width: ${w}px; max-width: 100%; box-sizing: border-box; padding: 0 10px; border: 1px solid ${T.borderStrong}; border-radius: ${T.r.control}; background: ${T.surface}; color: ${T.muted}">${icon(I.search)}<input type="search" aria-label="${label}" placeholder="${placeholder}" style="flex: 1; min-width: 0; border: none; outline: none; font: inherit; color: ${T.text}; background: transparent"></label>`
const fieldGrid = (pairs, cols = 3) => `<dl style="margin: 0; display: grid; grid-template-columns: repeat(auto-fill, minmax(${cols === 2 ? 220 : 180}px, 1fr)); gap: 16px 24px">${pairs.map(([l, v]) => field(l, v)).join('')}</dl>`
const input = (label, value = '', { hint, error, type = 'text', placeholder = '', textarea = false, rows = 3 } = {}) => `<label style="display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 500; color: ${T.text}">${label}${textarea
  ? `<textarea rows="${rows}" style="padding: 8px 10px; border: 1px solid ${error ? T.bad[0] : T.borderStrong}; border-radius: ${T.r.control}; font: inherit; font-size: 14px; font-weight: 400; color: ${T.text}; resize: vertical">${value}</textarea>`
  : `<input type="${type}" value="${value}" placeholder="${placeholder}"${error ? ' aria-invalid="true"' : ''} style="height: 40px; box-sizing: border-box; padding: 0 10px; border: 1px solid ${error ? T.bad[0] : T.borderStrong}; border-radius: ${T.r.control}; background: ${T.surface}; font: inherit; font-size: 14px; font-weight: 400; color: ${T.text}">`}${hint ? `<span style="font-size: 12px; font-weight: 400; color: ${T.muted}">${hint}</span>` : ''}${error ? `<span style="font-size: 12px; font-weight: 500; color: ${T.bad[0]}">${error}</span>` : ''}</label>`
const select = (label, options, { hint } = {}) => `<label style="display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 500; color: ${T.text}">${label}<select style="height: 40px; padding: 0 10px; border: 1px solid ${T.borderStrong}; border-radius: ${T.r.control}; background: ${T.surface}; font: inherit; font-size: 14px; font-weight: 400; color: ${T.text}">${options.map((o) => `<option>${o}</option>`).join('')}</select>${hint ? `<span style="font-size: 12px; font-weight: 400; color: ${T.muted}">${hint}</span>` : ''}</label>`
const check = (label, checked = false) => `<label style="display: flex; align-items: flex-start; gap: 10px; font-size: 14px; color: ${T.text}; cursor: pointer"><input type="checkbox"${checked ? ' checked' : ''} style="width: 18px; height: 18px; margin: 1px 0 0; accent-color: ${T.accent}; flex: none">${label}</label>`
const sr = (t) => `<span style="position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0)">${t}</span>`

// Public portal page: no admin shell; a phone-first single column.
const portalPage = ({ file, title, main, w = 390, h, state = '{}', vals = 'return {};', fixed = true }) => {
  const doc = `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>${title}</title>
<script src="./support.js"></script>
</head>
<body>
<x-dc>
<helmet>
<link rel="preconnect" href="https://fonts.googleapis.com">
<link href="https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&amp;display=swap" rel="stylesheet">
<style>
${css}
</style>
</helmet>
<div style="${fixed ? `width: ${w}px; ` : ''}min-height: ${h}px; box-sizing: border-box; font-family: ${font}; font-size: 15px; line-height: 22px; color: ${T.text}; background: ${T.bg}">
<header style="height: 56px; display: flex; align-items: center; gap: 10px; padding: 0 16px; background: ${T.surface}; border-bottom: 1px solid ${T.border}">
<span style="width: 26px; height: 26px; border-radius: 7px; background: ${T.accent}; color: #FFFFFF; display: flex; align-items: center; justify-content: center; font-weight: 700; font-size: 12px">C</span>
<span style="font-weight: 600">CoreSuite</span>
<span style="margin-left: auto; display: flex; align-items: center; gap: 6px; font-size: 12px; color: ${T.muted}">${icon('<rect x="5" y="11" width="14" height="10" rx="2"></rect><path d="M8 11V8a4 4 0 0 1 8 0v3"></path>', 14)}Secure link</span>
</header>
<main style="max-width: 640px; margin: 0 auto; box-sizing: border-box; padding: 16px 16px 32px; display: flex; flex-direction: column; gap: 16px">
${main}
</main>
</div>
</x-dc>
<script type="text/x-dc" data-dc-script data-props='{"$preview":{"width":${w},"height":${h}}}'>
class Component extends DCLogic {
  constructor(props) { super(props); this.state = ${state}; }
  renderVals() {
    const s = this.state;
    ${vals}
  }
}
</script>
</body>
</html>
`
  writeFileSync(join(OUT, file), doc)
  console.log(file, doc.length)
}

export { tabsStatic, listCard, searchBox, fieldGrid, input, select, check, sr, portalPage }

// Shows a merge tag such as {{Link}} as text: the canvas would otherwise read it as a template hole.
const lit = (text) => String(text).replace(/\{\{(\w+)\}\}/g, '{{lb}}$1{{rb}}')
export { lit }

// File field (slice 21): a <label> drop zone around a visually hidden <input type="file">, so the whole zone opens the
// picker and accepts a dropped file. States: empty, chosen (name, size, Replace / Remove), error (danger border + message).
const fileIcon = '<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"></path><path d="M14 3v5h5"></path>'
const fileField = (label, accept, { file, size, error } = {}) => {
  const lbl = `<span style="font-size: 13px; font-weight: 500; color: ${T.text}">${label}</span>`
  const err = error ? `<span role="alert" style="font-size: 12px; font-weight: 500; color: ${T.bad[0]}">${error}</span>` : ''
  if (file) return `<div style="display: flex; flex-direction: column; gap: 6px">${lbl}<div style="display: flex; align-items: center; gap: 12px; padding: 10px 12px; border: 1px solid ${error ? T.bad[0] : T.borderStrong}; border-radius: ${T.r.control}; background: ${T.surface}">
<span style="width: 36px; height: 36px; border-radius: 8px; background: ${T.accentSoft}; color: ${T.accent}; display: flex; align-items: center; justify-content: center; flex: none">${icon(fileIcon, 18)}</span>
<div style="flex: 1; min-width: 0"><div style="font-weight: 500; overflow: hidden; text-overflow: ellipsis; white-space: nowrap">${file}</div><div style="font-size: 12px; color: ${T.muted}">${size}</div></div>
${btn('ghost', 'Replace', { size: 'sm' })}${btn('ghost', 'Remove', { size: 'sm' })}</div>${err}</div>`
  return `<div style="display: flex; flex-direction: column; gap: 6px">${lbl}<label style="position: relative; display: flex; flex-direction: column; align-items: center; gap: 4px; padding: 20px 16px; border: 1px dashed ${error ? T.bad[0] : T.borderStrong}; border-radius: ${T.r.control}; background: ${error ? T.bad[1] : T.subtle}; text-align: center; cursor: pointer">
<span style="color: ${T.muted}; display: flex">${icon('<path d="M12 16V4"></path><path d="m6 10 6-6 6 6"></path><path d="M4 20h16"></path>', 20)}</span>
<span style="font-size: 14px; color: ${T.text}"><span style="font-weight: 600; color: ${T.accent}">Choose a file</span> or drag it here</span>
<span style="font-size: 12px; color: ${T.muted}">${accept}</span><input type="file" style="position: absolute; width: 1px; height: 1px; opacity: 0"></label>${err}</div>`
}
export { fileField }
