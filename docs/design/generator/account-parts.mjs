// Slice 32: parts shared by the two account boards (AccountSignIn, AccountSecurity): the centred single-card page
// (server-rendered, no app sidebar), fields with error variants, the QR placeholder and the recovery code grid.
import { T, btn } from './build.mjs'

export const when = (hole, html) => `<sc-if value="{{${hole}}}" hint-placeholder-val="{{ false }}">${html}</sc-if>`
// Error holes: ep('ePw', text) gives { ePw, ePwNo, ePwText } so a field can show an error variant or its plain variant.
export const ep = (name, text) => ({ [name]: !!text, [name + 'No']: !text, [name + 'Text']: text })

const mark = `<div style="display: flex; align-items: center; gap: 10px"><span aria-hidden="true" style="width: 28px; height: 28px; border-radius: 7px; background: ${T.accent}; color: #FFFFFF; display: flex; align-items: center; justify-content: center; font-weight: 700; font-size: 13px">C</span><span style="font-weight: 600; font-size: 15px">CoreSuite</span></div>`
export const centred = (inner, w = 400) => `<div style="min-height: 100vh; box-sizing: border-box; display: flex; flex-direction: column; align-items: center; gap: 24px; padding: 48px 16px 40px; font-family: Inter, system-ui, sans-serif; font-size: 14px; line-height: 20px; color: ${T.text}; background: ${T.bg}">${mark}<main style="width: 100%; max-width: ${w}px; display: flex; flex-direction: column; gap: 16px">${inner}</main></div>`
export const panel = (inner) => `<section style="display: flex; flex-direction: column; gap: 16px; padding: 24px; border: 1px solid ${T.border}; border-radius: ${T.r.card}; background: ${T.surface}">${inner}</section>`
export const h1 = (t) => `<h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; letter-spacing: -0.01em">${t}</h1>`
export const p = (t, small = false) => `<p style="margin: 0; color: ${T.text2}${small ? `; font-size: 13px` : ''}">${t}</p>`
export const step = (n, t) => `<div style="display: flex; gap: 10px; font-weight: 600"><span style="flex: none; width: 22px; height: 22px; border-radius: 999px; background: ${T.accentSoft}; color: ${T.accent}; font-size: 12px; display: flex; align-items: center; justify-content: center">${n}</span><span>${t}</span></div>`

// Field. o: value, type, hint, ph, auto, code (6-digit one-time-code field), error.
export const f = (label, o = {}) => `<label style="display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 500; color: ${T.text}">${label}<input type="${o.type || 'text'}" value="${o.value || ''}" placeholder="${o.ph || ''}"${o.auto ? ` autocomplete="${o.auto}"` : ''}${o.code ? ' inputmode="numeric" pattern="[0-9]*" maxlength="6"' : ''}${o.error ? ' aria-invalid="true"' : ''} style="height: 40px; box-sizing: border-box; padding: 0 10px; border: 1px solid ${o.error ? T.bad[0] : T.borderStrong}; border-radius: ${T.r.control}; background: ${T.surface}; font: inherit; font-size: ${o.code ? 18 : 14}px; font-weight: 400; color: ${T.text}${o.code ? '; letter-spacing: 0.3em; font-family: ui-monospace, Consolas, monospace' : ''}">${o.hint ? `<span style="font-size: 12px; font-weight: 400; color: ${T.muted}">${o.hint}</span>` : ''}${o.error ? `<span role="alert" style="font-size: 12px; font-weight: 500; color: ${T.bad[0]}">${o.error}</span>` : ''}</label>`
export const fe = (label, o, name) => when(name, f(label, { ...o, error: `{{${name}Text}}` })) + when(name + 'No', f(label, o))
export const errBox = (name) => when(name, `<div role="alert" style="padding: 10px 12px; border: 1px solid ${T.bad[2]}; border-radius: ${T.r.control}; background: ${T.bad[1]}; color: ${T.bad[0]}; font-size: 13px; font-weight: 500">{{${name}Text}}</div>`)

export const cb = (kind, text, hole, full = true) => btn(kind, text).replace('type="button"', `type="button" onClick="{{${hole}}}"`).replace('display: inline-flex', full ? 'display: flex; width: 100%' : 'display: inline-flex')
export const lk = (text, hole) => `<button type="button" onClick="{{${hole}}}" style="padding: 0; border: none; background: transparent; font: inherit; font-weight: 500; color: ${T.accent}; cursor: pointer; text-decoration: underline">${text}</button>`
export const disabled = (text, full = true) => btn('primary', text).replace('<button', '<button disabled aria-disabled="true"').replace('cursor: pointer', 'cursor: not-allowed; opacity: 0.5').replace('display: inline-flex', full ? 'display: flex; width: 100%' : 'display: inline-flex')


// A made-up QR code: three finder squares and pseudo-random modules. A prototype placeholder, not scannable.
export const qr = () => {
  let x = 7; const bit = () => ((x = (x * 1103515245 + 12345) & 0x7fffffff) >> 16) & 1
  const n = 25, m = 6, cells = []
  const finder = (c, r) => (c < 8 && r < 8) || (c > 16 && r < 8) || (c < 8 && r > 16)
  for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) if (!finder(c, r) && bit()) cells.push(`<rect x="${c * m}" y="${r * m}" width="${m}" height="${m}"/>`)
  const eye = (c, r) => `<rect x="${c * m}" y="${r * m}" width="${7 * m}" height="${7 * m}"/><rect x="${(c + 1) * m}" y="${(r + 1) * m}" width="${5 * m}" height="${5 * m}" fill="#fff"/><rect x="${(c + 2) * m}" y="${(r + 2) * m}" width="${3 * m}" height="${3 * m}"/>`
  return `<div style="display: flex; flex-direction: column; align-items: center; gap: 6px; padding: 12px; border: 1px solid ${T.border}; border-radius: ${T.r.control}; background: ${T.surface}; align-self: center"><svg role="img" aria-label="QR code placeholder" width="150" height="150" viewBox="0 0 ${n * m} ${n * m}" fill="${T.text}">${cells.join('')}${eye(0, 0)}${eye(18, 0)}${eye(0, 18)}</svg><span style="font-size: 11px; color: ${T.muted}">Placeholder, not a real code</span></div>`
}
export const scan = (target) => `${step(1, `Scan this QR code with an authenticator app (Google Authenticator, Microsoft Authenticator, 1Password...)`)}${qr()}
<div style="font-size: 13px; color: ${T.text2}">Can't scan? Enter this key${target ? ` in the app on your ${target}` : ''}:<div style="margin-top: 6px; padding: 8px 10px; border: 1px solid ${T.border}; border-radius: ${T.r.control}; background: ${T.subtle}; font-family: ui-monospace, Consolas, monospace; font-size: 14px; letter-spacing: 0.04em; overflow-wrap: anywhere; color: ${T.text}">JBSW Y3DP EHPK 3PXP MZXW 6YTB OI4Q</div></div>`

const codes = ['k3f9-x7q2', 'm8d2-p4wz', 'h5t7-c9ne', 'r2v6-j8ya', 'w4b1-n7ks', 'z9q3-e5hd', 'a6y8-t2fm', 'p7c4-u3gx', 'd1s5-l9rv', 'g8n2-b6jt']
export const codeGrid = () => `<ul aria-label="Recovery codes" style="margin: 0; padding: 12px 16px; list-style: none; display: grid; grid-template-columns: 1fr 1fr; gap: 8px 16px; border: 1px solid ${T.border}; border-radius: ${T.r.control}; background: ${T.subtle}; font-family: ui-monospace, Consolas, monospace; font-size: 15px; color: ${T.text}">${codes.map((c) => `<li>${c}</li>`).join('')}</ul>
<div style="display: flex; gap: 8px">${btn('secondary', 'Copy')}${btn('secondary', 'Download')}</div>`
// The "I have stored them" checkbox, two variants because the continue button is disabled until it is ticked.
export const stored = (go, text) => `${when('storedNo', `<label style="display: flex; gap: 10px; cursor: pointer"><input type="checkbox" onChange="{{toggleStored}}" style="width: 18px; height: 18px; margin: 1px 0 0; accent-color: ${T.accent}">I have stored my recovery codes</label>${disabled(text)}`)}${when('stored', `<label style="display: flex; gap: 10px; cursor: pointer"><input type="checkbox" checked onChange="{{toggleStored}}" style="width: 18px; height: 18px; margin: 1px 0 0; accent-color: ${T.accent}">I have stored my recovery codes</label>${cb('primary', text, go)}`)}`
export const RULE = 'At least 8 characters. Avoid common passwords and your email address.'

