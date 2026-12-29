import type { PermissionKey } from './roles-api'

type Label = Readonly<{
  group: string
  label: string
  text?: string
  /** Why the needed permissions belong to this one; said after "Also tick: ...". */
  needsReason?: string
}>

const see = (group: string, what: string): Label => ({ group, label: `See ${what}` })
const manage = (group: string, what: string): Label => ({ group, label: `Manage ${what}` })
const sensitive = 'Sensitive details'
const members = 'Members and roles'

/**
 * Every permission with its wording, in the order the page shows them (groups follow their first entry). A new permission
 * fails the type-check until it has a label here. What a permission includes and needs is not here: the server sends it.
 */
export const permissionLabels: Record<PermissionKey, Label> = {
  'candidates.read': { group: 'Candidates', label: 'See candidates', text: 'Names, contact details and progress' },
  'candidates.manage': {
    group: 'Candidates',
    label: 'Manage candidates',
    text: 'Invite, ask for changes, approve, activate and close',
    needsReason: 'The link sent to a candidate opens all of them.',
  },
  'employees.read': { group: 'Employees', label: 'See employees', text: 'Names, contact details, emergency contacts and sites' },
  'employees.manage': { group: 'Employees', label: 'Manage employees', text: 'Edit profiles, assign to sites and offboard' },
  'sensitive_data.read': {
    group: sensitive,
    label: 'See personal details',
    text: 'Reveals IRD number, bank account, tax code, date of birth, address, visa expiry and personal documents',
  },
  'health.read': { group: sensitive, label: 'See health answers', text: 'Reveals health answers and the topics to follow up' },
  'pay.read': { group: sensitive, label: 'See pay rates', text: 'Reveals pay rates and the agreements and contracts that state them' },
  'sensitive_views.read': { group: sensitive, label: 'See who viewed sensitive details', text: 'The list of views on a candidate or employee' },
  'company_data.export': {
    group: sensitive,
    label: 'Export all company data',
    text: 'Downloads everything of the company: every record and file, with bank details, IRD numbers, health answers and pay rates in readable form',
    needsReason: 'The file holds all of these.',
  },
  'contracts.read': see('Contracts', 'contracts'),
  'contracts.manage': manage('Contracts', 'contracts'),
  'contract_templates.read': see('Contract templates', 'contract templates'),
  'contract_templates.manage': manage('Contract templates', 'contract templates'),
  'hs.read': see('Health and safety', 'H&S documents'),
  'hs.manage': manage('Health and safety', 'H&S documents'),
  'sites.read': see('Sites', 'sites'),
  'sites.manage': manage('Sites', 'sites'),
  'emails.read': see('Emails', 'the email log and templates'),
  'emails.manage': manage('Emails', 'the email log and templates'),
  'members.read': { group: members, label: 'See members', text: 'Members and open invitations' },
  'members.invite': { group: members, label: 'Invite members', text: 'Only with roles that hold no more than their own' },
  'members.manage': { group: members, label: 'Manage members', text: 'Change roles and remove members' },
  'roles.manage': { group: members, label: 'Manage roles', text: 'Create, edit and delete custom roles' },
}
