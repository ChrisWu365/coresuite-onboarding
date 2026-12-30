using System.Diagnostics;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;
using static CoreSuite.IntegrationTests.InductionKit;

namespace CoreSuite.IntegrationTests;

/// <summary>500 ready candidates with documents, an agreement and two completed H&amp;S versions each (AC-62.19).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding), Trait("AC", "AC-62.19")]
public class BulkActivationSpeedTests(ApiFactory factory, ITestOutputHelper output) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    // More than 500 queued emails: removed, not sent, so no later test's sender run works through them.
    public Task DisposeAsync() => factory.EmptyEmailOutboxAsync();

    private const int Repeats = 3;

    [Fact]
    public async Task The_check_and_a_part_of_25_answer_in_time_and_others_are_answered_meanwhile()
    {
        using var company = await factory.NewSiteCompanyForActivationAsync();
        using var working = company.Enter();
        var completed = new[]
        {
            (await MandatoryDocumentAsync(company.Admin, "Speed one")).Id, (await MandatoryDocumentAsync(company.Admin, "Speed two")).Id,
        };
        var ids = await SeedAsync(500, completed);
        // Newer than every candidate, so each activation also assigns a document and queues an email.
        await MandatoryDocumentAsync(company.Admin, "Speed newer");

        await company.Admin.CheckAsync(ids);
        var one = await MeasureCheckAsync(company, ids[..1]);
        var fifty = await MeasureCheckAsync(company, ids[..50]);
        var all = await MeasureCheckAsync(company, ids);
        Assert.Equal([one.Statements, one.Statements], new[] { fifty.Statements, all.Statements });
        Assert.True(all.Time < TimeSpan.FromSeconds(2), $"The check of 500 took {all.Time}.");

        await company.Admin.ActivateAllAsync(ids[0]);
        List<TimeSpan> singles = [], parts = [];
        for (var repeat = 0; repeat < Repeats; repeat++)
        {
            singles.Add(await ActivateAsync(company, ids[(1 + repeat)..(2 + repeat)]));
            parts.Add(await ActivateAsync(company, ids[(4 + (repeat * 25))..(29 + (repeat * 25))]));
        }

        output.WriteLine($"SPEED median activation of 1: {Median(singles).TotalMilliseconds:F0} ms");
        output.WriteLine($"SPEED median activation of 25: {Median(parts).TotalMilliseconds:F0} ms");
        Assert.True(Median(parts) < TimeSpan.FromSeconds(5), $"A part of 25 took {Median(parts)}.");

        var rest = ids[(4 + (Repeats * 25))..];
        var run = Stopwatch.StartNew();
        var running = Task.Run(async () =>
        {
            foreach (var part in rest.Chunk(25))
            {
                await ActivateAsync(company, part);
            }
        });
        List<TimeSpan> meanwhile = [];
        while (!running.IsCompleted)
        {
            var watch = Stopwatch.StartNew();
            await company.Admin.CandidatePageAsync();
            meanwhile.Add(watch.Elapsed);
            await Task.Delay(TimeSpan.FromMilliseconds(200));
        }

        await running;
        output.WriteLine($"SPEED the remaining {rest.Length} in parts of 25: {run.Elapsed.TotalSeconds:F1} s");
        output.WriteLine($"SPEED list meanwhile: {meanwhile.Count} answers, median {Median(meanwhile).TotalMilliseconds:F0} ms, "
            + $"max {meanwhile.Max().TotalMilliseconds:F0} ms");
        Assert.True(Median(meanwhile) < TimeSpan.FromSeconds(1), $"The median list request took {Median(meanwhile)} during the run.");
        Assert.Equal(500, (await factory.EmployeesFromAsync(ids)).Count);
    }

    private static TimeSpan Median(List<TimeSpan> times) => times.Order().ElementAt(times.Count / 2);

    private async Task<(int Statements, TimeSpan Time)> MeasureCheckAsync(BulkCompany company, Guid[] ids)
    {
        List<TimeSpan> times = [];
        var statements = 0;
        for (var repeat = 0; repeat < Repeats; repeat++)
        {
            var before = factory.Statements.Count;
            var watch = Stopwatch.StartNew();
            var result = await company.Admin.CheckAsync(ids);
            times.Add(watch.Elapsed);
            statements = factory.Statements.Count - before;
            Assert.Equal((ids.Length, ids.Length), (result.DoneCount, result.EmailCount));
        }

        output.WriteLine($"SPEED median check of {ids.Length}: {Median(times).TotalMilliseconds:F0} ms, {statements} statements");
        return (statements, Median(times));
    }

    private static async Task<TimeSpan> ActivateAsync(BulkCompany company, Guid[] ids)
    {
        var watch = Stopwatch.StartNew();
        var result = await company.Admin.ActivateAllAsync(ids);
        var time = watch.Elapsed;
        Assert.All(result.People, person => Assert.Equal(ActivationOutcome.Done, person.Outcome));
        Assert.Equal(ids.Length, result.EmailCount);
        return time;
    }

    private Task<Guid[]> SeedAsync(int count, Guid[] documents) => factory.QueryAsync(async db =>
    {
        var versions = await db.HsDocumentVersions.AsNoTracking()
            .Where(version => documents.Contains(version.HsDocumentId)).Select(version => version.Id).ToListAsync();
        var people = Enumerable.Range(0, count)
            .Select(index => PagedListSeed.AddApplicant(db, $"Speed {index:D4}", CandidateStatus.ReadyForActivation))
            .ToList();
        foreach (var candidate in people)
        {
            var proof = File(candidate.Id, DocumentTypeIds.IdDocs);
            var agreement = File(candidate.Id, DocumentTypeIds.CandidateDocs);
            db.Documents.AddRange(proof, agreement);
            db.Contracts.Add(Contract.CreateForCandidate(candidate.Id, "Employment agreement", agreement.Id));
            foreach (var version in versions)
            {
                var row = new CandidateHsVersion(candidate.Id, version);
                row.RecordQuizAttempt(true, DateTimeOffset.UtcNow);
                db.CandidateHsVersions.Add(row);
            }
        }

        await db.SaveChangesAsync();
        return people.Select(candidate => candidate.Id).ToArray();
    });

    private static Document File(Guid candidateId, short type) => new()
    {
        Id = Guid.CreateVersion7(),
        DocumentTypeId = type,
        CandidateId = candidateId,
        OriginalFileName = "file.pdf",
        ContentType = "application/pdf",
        SizeBytes = 10,
        StorageKey = Guid.NewGuid().ToString("N"),
    };
}
