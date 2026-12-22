// Slice 42: how the company's name shows. The email as received (sender, reply-to, sign-off), the top of the candidate and
// H&S portals (390 px phones) and the placeholder list of the email template editor. One board: the State tweak starts from
// a situation, the dashed strip changes reply-to, layout and link.
import { T, icon, badge, btn, card, input, pageHead, page, lit } from './build.mjs'
import { when, click } from './members-parts.mjs'

const lock = icon('<rect x="5" y="11" width="14" height="10" rx="2"></rect><path d="M8 11V8a4 4 0 0 1 8 0v3"></path>', 14)
const small = (t) => `<p style="margin: 0; font-size: 13px; color: ${T.muted}">${t}</p>`
const pick = (list) => `<div style="display: flex; flex-wrap: wrap; gap: 4px"><sc-for list="{{${list}}}" as="o" hint-placeholder-count="2"><button type="button" aria-pressed="{{o.on}}" onClick="{{o.pick}}" style="height: 28px; padding: 0 10px; border: 1px solid {{o.line}}; border-radius: ${T.r.pill}; background: {{o.fill}}; color: {{o.ink}}; font: inherit; font-size: 12px; font-weight: 500; cursor: pointer">{{o.label}}</button></sc-for></div>`
const strip = `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; padding: 8px 12px; border: 1px dashed ${T.borderStrong}; border-radius: ${T.r.card}; font-size: 12px; color: ${T.muted}"><span style="font-weight: 600">Prototype only</span><span>Reply-to address</span>${pick('replyOpts')}<span>Sign-off layout</span>${pick('layoutOpts')}<span>Portal link</span>${pick('linkOpts')}</div>`

// ---------- the email as received ----------
const hdr = (k, v) => `<div style="display: flex; gap: 12px"><span style="flex: 0 0 72px; color: ${T.muted}">${k}</span><span style="min-width: 0; overflow-wrap: anywhere; color: ${T.text}">${v}</span></div>`
const intro = 'Hello Alex Taylor,\n\nPlease complete your details for the Warehouse Operator role using your personal link:\n\nhttps://example.com/apply/sample-link\n\nThe link expires on 31 December 2026 12:00 UTC.\n\nKind regards,\n'
const pre = (t) => `<div style="white-space: pre-wrap; color: ${T.text}">${t}</div>`
const mail = card({ title: 'Email as received', aside: `<span style="font-size: 13px; color: ${T.muted}">Sample data</span>`, body: `<div style="display: flex; flex-direction: column; gap: 16px">
<div style="display: flex; flex-direction: column; gap: 4px; padding-bottom: 12px; border-bottom: 1px solid #F1F0EC; font-size: 13px; line-height: 20px">
${hdr('From', 'Harbour Crew &lt;no-reply@coresuite.example&gt;')}${hdr('To', 'Alex Taylor &lt;alex.taylor@example.com&gt;')}
${when('reply', hdr('Reply-To', 'office@harbourcrew.example.com'))}${hdr('Subject', '<strong>Please complete your candidate details</strong>')}</div>
${when('lDefault', pre(intro + 'Harbour Crew'), true)}${when('lEdited', pre(intro + 'The Harbour Crew office team'))}
<p style="margin: 0; padding-top: 12px; border-top: 1px solid #F1F0EC; font-size: 12px; color: ${T.muted}">You received this email because your onboarding has been started. If you did not expect it, please ignore it and do not use the link.</p></div>` })
const mailNotes = `<div style="display: flex; flex-direction: column; gap: 12px">${small("The sender's display name is the company's name alone. The sending address stays the platform's own.")}
${when('reply', small('A reply goes to the company\'s reply-to address.'))}${when('replyNo', small('This company has no reply-to address, so the email has no Reply-To line.'), true)}
${when('lDefault', small('The Default layout signs off with the company\'s name.'), true)}${when('lEdited', small("The company edited its layout, so its own sign-off stays unchanged: this slice does not rewrite edited wording."))}</div>`

// ---------- portals: 390 px phones ----------
const phone = (title, inner) => `<div style="flex: none; width: 390px; box-sizing: border-box; border: 1px solid ${T.borderStrong}; border-radius: 20px; overflow: hidden; background: ${T.bg}; font-size: 15px; line-height: 22px"><div style="padding: 8px 16px; font-size: 12px; color: ${T.muted}; background: ${T.subtle}; border-bottom: 1px solid ${T.border}">${title}</div>
<header style="height: 56px; display: flex; align-items: center; gap: 10px; padding: 0 16px; background: ${T.surface}; border-bottom: 1px solid ${T.border}"><span aria-hidden="true" style="width: 26px; height: 26px; border-radius: 7px; background: ${T.accent}; color: #FFFFFF; display: flex; align-items: center; justify-content: center; font-weight: 700; font-size: 12px">C</span><span style="font-weight: 600">CoreSuite</span>${when('valid', `<span style="padding-left: 10px; border-left: 1px solid ${T.borderStrong}; font-size: 14px; font-weight: 500; color: ${T.text2}; overflow-wrap: anywhere">Harbour Crew</span>`)}<span style="margin-left: auto; display: flex; align-items: center; gap: 6px; font-size: 12px; color: ${T.muted}">${lock}Secure link</span></header>
<div style="padding: 16px; display: flex; flex-direction: column; gap: 16px; min-height: 250px; box-sizing: border-box">${inner}</div></div>`
const pcard = (inner) => `<section style="background: ${T.surface}; border: 1px solid ${T.border}; border-radius: 12px; padding: 20px 16px; display: flex; flex-direction: column; gap: 12px">${inner}</section>`
const h1 = (t) => `<h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; letter-spacing: -0.01em">${t}</h1>`
const refusal = `${when('invalid', pcard(`<span style="width: 44px; height: 44px; border-radius: 999px; background: ${T.neutral[1]}; border: 1px solid ${T.neutral[2]}; color: ${T.neutral[0]}; display: flex; align-items: center; justify-content: center">${icon('<circle cx="12" cy="12" r="9"></circle><path d="m15 9-6 6M9 9l6 6"></path>', 22, 'currentColor', 2)}</span><h2 style="margin: 0; font-size: 17px; line-height: 24px; font-weight: 600">{{lTitle}}</h2><p style="margin: 0; font-size: 14px; color: ${T.text2}">{{lText}}</p>`))}`
const candidate = phone('Candidate portal', `${when('valid', pcard(`${h1('Complete your details')}<div style="display: flex; flex-direction: column; gap: 2px"><span style="font-weight: 600">Ella</span><span style="color: ${T.text2}">Warehouse assistant</span></div><span style="font-size: 13px; color: ${T.muted}">This link expires 15 Dec 2026.</span>`))}${refusal}`)
const hs = phone('H&amp;S portal', `${when('valid', pcard(`${h1('Hello Aroha')}<p style="margin: 0; font-size: 14px; color: ${T.text2}">Please read each document and acknowledge it.</p><span style="font-size: 13px; color: ${T.muted}">This link expires 20 Dec 2026.</span><span>${badge('warn', 'Pending')}</span>`))}${refusal}`)
const portals = card({ title: 'Candidate and H&S portal pages', aside: `<span style="font-size: 13px; color: ${T.muted}">The company name is at the top, in the header. The invitation page does the same.</span>`, body: `<div style="display: flex; flex-wrap: wrap; gap: 24px; align-items: flex-start">${candidate}${hs}
<div style="flex: 1 1 240px; display: flex; flex-direction: column; gap: 12px">${when('valid', small('The link is valid, so the page names the company.'), true)}${when('invalid', small('The link is not valid, so no company name appears anywhere on the page. Nothing says whether the company exists.'))}</div></div>` })

// ---------- email template editor: the placeholder list ----------
const sample = [['Name', 'Alex Taylor'], ['Position', 'Warehouse Operator'], ['Link', 'https://example.com/apply/sample-link'], ['ExpiresAt', '31 December 2026 12:00 UTC'], ['CompanyName', 'Harbour Crew']]
const chip = (p) => `<span style="display: inline-flex; align-items: center; gap: 6px; height: 26px; padding: 0 8px; border-radius: ${T.r.control}; background: ${p === 'CompanyName' ? T.accentSoft : '#F1F0EC'}; font-family: ui-monospace, SFMono-Regular, Menlo, monospace; font-size: 12px; color: ${T.text}">{{lb}}${p}{{rb}}${p === 'Link' ? `<span style="font-family: Inter, system-ui, sans-serif; font-weight: 600; color: ${T.bad[0]}">required</span>` : ''}</span>`
const editor = card({ title: 'Email template editor · Employee onboarding invitation', body: `<div style="display: flex; flex-wrap: wrap; gap: 24px; align-items: flex-start"><div style="flex: 1 1 380px; min-width: 0; display: flex; flex-direction: column; gap: 16px">
${input('Subject', 'Please complete your candidate details')}${input('Body', lit(intro.replace('Hello Alex Taylor', 'Hello {{Name}}').replace('Warehouse Operator', '{{Position}}').replace('https://example.com/apply/sample-link', '{{Link}}').replace('31 December 2026 12:00 UTC', '{{ExpiresAt}}') + '{{CompanyName}}'), { textarea: true, rows: 10 })}
<div style="display: flex; gap: 8px">${btn('primary', 'Save')}${btn('secondary', 'Preview')}</div></div>
<div style="flex: 1 1 340px; min-width: 0; display: flex; flex-direction: column; gap: 8px"><span style="font-size: 13px; font-weight: 500">Placeholders</span>
${sample.map(([p, v]) => `<div style="display: flex; flex-wrap: wrap; align-items: center; gap: 4px 10px">${chip(p)}<span style="font-size: 13px; color: ${T.muted}">${p === 'Link' ? '' : 'Sample: '}${v}</span></div>`).join('\n')}
${small('The predefined Default layout signs off with the company name placeholder. Companies that never edited it get it too.')}</div></div>` })

const body = `${strip}
<div style="display: flex; flex-wrap: wrap; gap: 20px; align-items: flex-start"><div style="flex: 2 1 520px; min-width: 0">${mail}</div><div style="flex: 1 1 280px; min-width: 0">${mailNotes}</div></div>
${portals}${editor}`

const MAP = {
  'Email: Default layout, reply-to set': {}, 'Email: Default layout, no reply-to': { reply: false }, 'Email: edited layout': { layout: 'edited' },
  'Portal: link valid': {}, 'Portal: link unknown': { link: 'unknown' }, 'Portal: link expired': { link: 'expired' }, 'Portal: company unavailable': { link: 'unavailable' },
  'Template editor: placeholders': {},
}
page({
  file: 'CompanyName.dc.html', title: 'Company name in emails and portals', active: 'templates', h: 2000,
  main: `${pageHead({ title: 'Company name in emails and portals', crumbs: [['Email templates', 'EmailTemplates.dc.html'], ['Company name']] })}\n${body}`,
  state: '{ from: null }',
  props: { state: { editor: 'enum', options: Object.keys(MAP), default: 'Email: Default layout, reply-to set' } },
  vals: `const MAP = ${JSON.stringify(MAP)};
    const start = this.props.state ?? 'Email: Default layout, reply-to set';
    const cur = s.from !== start ? Object.assign({ reply: true, layout: 'default', link: 'valid' }, MAP[start]) : s;
    const set = (n) => this.setState(Object.assign({}, cur, { from: start }, n));
    const opts = (list, on, fn) => list.map(([label, v]) => ({ label, on: on === v, line: on === v ? '#4338CA' : '#D4D1CA', fill: on === v ? '#EEF2FF' : '#FFFFFF', ink: on === v ? '#4338CA' : '#4A5361', pick: () => fn(v) }));
    const L = { unknown: ['This link is not valid', 'Check that you copied the whole link, or ask for it to be sent again.'], expired: ['Link expired for your security', 'For your security, this link is no longer valid. We can email you a new one.'], unavailable: ['This page is not available right now', 'Please contact your employer.'] }[cur.link] || ['', ''];
    return { reply: cur.reply, replyNo: !cur.reply, lDefault: cur.layout === 'default', lEdited: cur.layout === 'edited', valid: cur.link === 'valid', invalid: cur.link !== 'valid', lTitle: L[0], lText: L[1],
      replyOpts: opts([['Set', true], ['None', false]], cur.reply, (v) => set({ reply: v })), layoutOpts: opts([['Default', 'default'], ['Edited', 'edited']], cur.layout, (v) => set({ layout: v })),
      linkOpts: opts([['Valid', 'valid'], ['Unknown', 'unknown'], ['Expired', 'expired'], ['Unavailable', 'unavailable']], cur.link, (v) => set({ link: v })) };`,
})
