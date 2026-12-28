using CoreSuite.Modules.Hr.Features.Documents;

namespace CoreSuite.Modules.Hr.Features.ContractTemplates.GetContractTemplateSample;

/// <summary>
/// The skeleton of a New Zealand employment agreement: the usual headings, a placeholder under each, and every merge tag
/// once. It holds no drafted clauses on purpose: the wording is the employer's, reviewed by their own adviser (PRD §10).
/// </summary>
internal static class ContractSample
{
    public static byte[] Build() => SampleDocxBuilder.Build("Individual employment agreement", SampleDocument.ContractMarker,
    [
        new("Parties",
            "Employer: [employer's legal name and address]",
            "Employee: {{legal_full_name}}, known as {{preferred_name}}, of {{residential_address}}",
            "IRD number: {{ird_number}}"),
        new("Role and duties",
            "Position: {{job_role}}",
            "[Describe the duties of the position, the reporting line and any other work the employee may be asked to do.]"),
        new("Place and hours of work",
            "Start date: {{start_date}}",
            "[State the usual place of work, the days and hours, breaks, and how overtime is agreed.]"),
        new("Wages",
            "Hourly rate: {{hourly_rate}}, paid [weekly or fortnightly] into the bank account the employee gives.",
            "[State holiday pay, public holidays, leave entitlements and any allowances.]"),
        new("Employment relationship problems",
            "[Explain how a problem is raised and resolved, and the employee's right to personal grievance and mediation services.]"),
        new("Employee protection provision",
            "[State what happens to the employee if the business is sold or contracted out, as the law requires.]"),
        new("Conditions of the offer",
            "[State each condition of the offer, such as the right to work and the H&S induction, and what happens when one is not met.]"),
        new("Termination",
            "[State the notice period, and the grounds and process for ending the employment.]"),
        new("Signatures",
            "Agreement date: {{agreement_date}}",
            "[Signature blocks for the employer and the employee.]"),
    ]);
}
