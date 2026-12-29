/** Query keys several features invalidate (a candidate conversion changes the employee list). */
export const candidatesQueryKey = ['candidates'] as const
export const sitesQueryKey = ['sites'] as const
export const employeesQueryKey = ['employees'] as const
/** The members page's list: a role that is saved or deleted changes what it shows and offers. */
export const membersQueryKey = ['members'] as const

/** Assignments of one site (the site page lists them; assigning or ending from any page changes them). */
export const siteAssignmentsKey = (siteId: string) => ['sites', 'assignments', siteId] as const

/** One employee's detail page data (documents included: uploading a contract adds a document). */
export const employeeDetailKey = (id: string) => [...employeesQueryKey, 'detail', id] as const

/** H&S documents: the list, and one document's detail page (publishing or toggling changes both). */
export const hsDocumentsQueryKey = ['hs-documents'] as const
export const hsDocumentDetailKey = (id: string) => [...hsDocumentsQueryKey, 'detail', id] as const

/** Email templates: the list, and one template's edit page (saving or resetting changes both). */
export const emailTemplatesQueryKey = ['email-templates'] as const
export const emailTemplateDetailKey = (key: string) => [...emailTemplatesQueryKey, 'detail', key] as const

/** Contract templates: the list, and one template's detail page (publishing or toggling changes both). */
export const contractTemplatesQueryKey = ['contract-templates'] as const
export const contractTemplateDetailKey = (id: string) => [...contractTemplatesQueryKey, 'detail', id] as const

/** The email log: an action that queues emails invalidates this prefix. */
export const emailOutboxPrefix = ['email-outbox'] as const

/** Everything on the dashboard (overview, activity, sidebar counts): an action that changes a count invalidates this prefix. */
export const dashboardQueryKey = ['dashboard'] as const

/** The "Who viewed sensitive details" list of one person's page (candidate or employee). An action that writes an entry (a Show, a download) invalidates the prefix. */
export const sensitiveViewsQueryKey = ['sensitive-views'] as const
export const sensitiveViewsKey = (subject: 'candidates' | 'employees', id: string) => [...sensitiveViewsQueryKey, subject, id] as const

/** The set-up status (AC-48.1): adding or (de)activating a template, H&S document or site, and inviting, invalidates it. */
export const setupStatusKey = [...dashboardQueryKey, 'setup'] as const

/** The next candidate to activate (AC-48.11), shown in the message after an activation. */
export const nextToActivateKey = [...candidatesQueryKey, 'next-to-activate'] as const
