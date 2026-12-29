// Mirror the server's `BulkLimits`: more than this in one request is refused.
/** `BulkLimits.MaxPeople`: people in one bulk action or one H&S assignment (AC-53.6). */
export const MAX_PEOPLE = 500
/** `BulkLimits.MaxHsDocuments`: H&S documents in one bulk assignment (AC-53.16). */
export const MAX_HS_DOCUMENTS = 20
