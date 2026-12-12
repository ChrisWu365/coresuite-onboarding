namespace CoreSuite.Modules.Hr.Features.ContractTemplates.GetContractTemplateSample;

/// <summary>The starter contract template download (AC-20.5): generated, never stored, never seeded.</summary>
public static class GetContractTemplateSampleHandler
{
    public const string FileName = "contract-template-sample.docx";

    public static byte[] Handle() => ContractSample.Build();
}
