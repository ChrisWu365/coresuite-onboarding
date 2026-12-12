namespace CoreSuite.Modules.Hr.Features.HsDocuments.GetHsDocumentSample;

/// <summary>The starter H&amp;S document download (AC-20.8): generated, never stored, never seeded.</summary>
public static class GetHsDocumentSampleHandler
{
    public const string FileName = "hs-document-sample.docx";

    public static byte[] Handle() => HsSample.Build();
}
