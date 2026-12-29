# How long records are kept, and by whom

Read before changing anything that deletes, exports or keeps personal data. Written for slice 51 (2026-12-30) by the agent under the human's delegation. **Legal: not checked by a lawyer.** legislation.govt.nz refuses automated reading, so no Act was opened: a rule marked (S) comes from a search excerpt of the Act or page named, (P) from a page that was read.

## Who must keep the records
**The company (our customer), not CoreSuite.** The duties below are duties of the employer. When a provider only stores or processes information for a company and does not use it for its own purposes, the Privacy Act 2020 section 11 treats the company as the holder; the company stays responsible (S: Privacy Commissioner, [Working with third-party providers](https://privacy.org.nz/publications/guidance-resources/working-with-third-party-providers)). So CoreSuite:
- gives the company everything before it leaves (slice 51);
- keeps nothing for the company after the waiting period (slice 60), because it has no purpose of its own for it (our reading of privacy principle 9);
- never uses customer data for its own purposes. Doing so would end this reasoning.

## The periods

| Record | Kept by the employer | Source |
|---|---|---|
| Wages and time records, holiday and leave records | 6 years, also after the employee left. CoreSuite is no payroll and holds no hours, wages paid or leave, but it holds some of the details such records name (name, address, position, start date, pay rate) | P: [Employment New Zealand, record-keeping](https://www.employment.govt.nz/starting-employment/rights-and-responsibilities/record-keeping). S: Employment Relations Act 2000 s 130, Holidays Act 2003 s 81 ("not less than 6 years after the date" of the entry) |
| Employment agreement, signed or only offered | A copy must be kept, and the duty cannot be passed to the employee. **No source we read gives a period after the employment ends.** Cautious choice: 7 years after the end, as the tax records below | P: Employment New Zealand (same page). S: Employment Relations Act 2000 s 64 |
| Tax code declaration (IR330), KiwiSaver forms, wage records for tax | 7 years after the last wage payment (IR330) or after the person leaves (KiwiSaver) | S: Inland Revenue [IR330](https://www.ird.govt.nz/-/media/project/ir/home/documents/forms-and-guides/ir300---ir399/ir330/ir330.pdf), [IR335](https://www.ird.govt.nz/-/media/project/ir/home/documents/forms-and-guides/ir300---ir399/ir335/ir335.pdf), [KS4](https://www.ird.govt.nz/-/media/project/ir/home/documents/forms-and-guides/ir1---ir99/ks4/ks4.pdf) |
| Notifiable health and safety events | 5 years from the notice. CoreSuite does not hold them | S: Health and Safety at Work Act 2015 s 57 |
| Health monitoring | 30 years, asbestos 40. CoreSuite does not hold it: the health answers of the onboarding are no monitoring | S: [WorkSafe, general risk and workplace management](https://www.worksafe.govt.nz/managing-health-and-safety/businesses/general-requirements-for-workplaces/general-risk-and-workplace-management-part-1/) |
| H&S inductions and acknowledgements | No period found. Cautious choice: with the employment agreement | none found |
| Right to work and visa evidence | No period found for employers. Cautious choice: with the employment agreement | none found |
| Applicants who were not employed | Destroy securely once there is no purpose left, unless they agreed to stay on file. No number of months is given | S: Privacy Commissioner, [Recruitment](https://www.privacy.org.nz/resources-and-learning/a-z-topics/recruitment/). P: [Principle 9](https://www.privacy.org.nz/privacy-principles/9/) |
| Everything else about a person | Not longer than there is a lawful purpose | P: Principle 9 |

The Employment Leave Act 2026 replaces the Holidays Act on 6 August 2028 (S: [MBIE](https://www.mbie.govt.nz/business-and-employment/employment-and-skills/employment-legislation-reviews/holidays-act-reform-employment-leave-act)): check the leave row again then.

## What follows for the product
- The export and its screen say that the company must keep these records itself, and for how long, before its data is deleted.
- No automatic deletion of single records exists. **Gap**: a company cannot delete an applicant it did not employ, which principle 9 asks of it. It has no slice yet.
- **Deleting a company** (slice 60): 90 days after the request everything of the company is deleted, by the database functions `hr.delete_due_tenant` and `identity.delete_due_tenant`, which check themselves that it is due. **A slice that adds a table, a column that names a stored file, or a place that stores files must add it to these functions** (a new migration with `CREATE OR REPLACE FUNCTION`); a test fails until it does. It must also decide what the export does with it.
- The proof of a deletion (`identity.tenant_deletions` and the list outside the database) names no person and no company, only ids, and has no end date. Not checked by a lawyer.
- An account goes with its company when no other company has it as a member or in its history and it holds no platform right.
- Backups are outside every deletion for a while: at least 7 days on the server (the last 7 are never deleted, however old), and on the operator's computer 14 days plus one per month for 6 months (`deploy/README.md`, "Backups").
