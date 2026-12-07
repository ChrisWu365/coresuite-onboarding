using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.TestSupport;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the agreement signing tests (Slice 14): requests, bodies and what a signing leaves behind.</summary>
internal static class SigningKit
{
    public const string Ip = "203.0.113.9";

    public static string SignUrl(string token) => $"{PortalUrl}/{token}/agreement/sign";

    public static string SignedUrl(string token) => $"{PortalUrl}/{token}/agreement/signed";

    public static async Task<HttpResponseMessage> PostSignAsync(
        this HttpClient client, string token, object body, string ip = Ip, string userAgent = "TestAgent/1.0")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SignUrl(token)) { Content = JsonContent.Create(body) };
        request.Headers.Add(ClientAddressFilter.RemoteIpHeader, ip);
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        return await client.SendAsync(request);
    }

    public static object Typed(string name, bool consent = true) => new { consent, typedSignature = name };

    public static object Drawn(bool consent = true) =>
        new { consent, drawnSignaturePng = Convert.ToBase64String(PngKit.Png(120, 50, stroke: true)) };

    public static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    /// <summary>The hash of what the fake converter produced: the unsigned agreement of every candidate in these tests.</summary>
    public static string UnsignedHash() => Sha256(System.Text.Encoding.ASCII.GetBytes(FakePdfConverter.Output));

    public static async Task<string> LegalNameAsync(this ApiFactory factory, Guid id) => (await factory.CandidateAsync(id)).LegalFullName;

    public static Task<List<ContractSignature>> SignaturesOfAsync(this ApiFactory factory, Guid candidateId) =>
        factory.QueryAsync(db => db.ContractSignatures.AsNoTracking().Where(signature => signature.CandidateId == candidateId).ToListAsync());

    public static async Task<HttpResponseMessage> SignOkAsync(this ApiFactory factory, string token, string legalName)
    {
        using var client = factory.CreateClient();
        var response = await client.PostSignAsync(token, Typed(legalName));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response;
    }

    public static async Task<byte[]> DownloadSignedAsync(this ApiFactory factory, string token)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(SignedUrl(token));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsByteArrayAsync();
    }
}
