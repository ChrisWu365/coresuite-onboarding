using System.Diagnostics.Metrics;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>The delivery counter (AC-18.2): one count per attempt, labelled by kind and outcome and nothing else.</summary>
public class EmailMeterTests
{
    private sealed class FakeSender(Func<string, bool> fails) : IEmailSender
    {
        public Task SendAsync(string kind, string to, string subject, string body, CancellationToken ct, IReadOnlyList<EmailAttachment>? attachments = null, EmailSenderIdentity? identity = null) =>
            fails(to) ? Task.FromException(new InvalidOperationException("refused")) : Task.CompletedTask;

        public Task<IReadOnlyList<BatchEmailResult>> SendBatchAsync(IReadOnlyList<BatchEmail> messages, CancellationToken ct)
        {
            if (messages.Any(message => message.To == "throw@example.com"))
            {
                return Task.FromException<IReadOnlyList<BatchEmailResult>>(new InvalidOperationException("down"));
            }

            return Task.FromResult<IReadOnlyList<BatchEmailResult>>(
                [.. messages.Select(message => fails(message.To) ? new BatchEmailResult(EmailFailureReason.InvalidRecipient) : BatchEmailResult.Ok)]);
        }
    }

    /// <summary>Collects the counter's measurements of one kind (other tests run in parallel with their own kinds).</summary>
    private sealed class Capture : IDisposable
    {
        private readonly MeterListener _listener = new();

        private readonly string _kind;

        public List<(string Kind, string Outcome, long Value, IReadOnlyList<string> TagNames)> Measurements { get; } = [];

        public Capture(string kind)
        {
            _kind = kind;
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == MeteredEmailSender.MeterName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            _listener.SetMeasurementEventCallback<long>(OnMeasurement);
            _listener.Start();
        }

        private void OnMeasurement(Instrument instrument, long value, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
        {
            string? kind = null;
            string? outcome = null;
            var names = new List<string>();
            foreach (var tag in tags)
            {
                names.Add(tag.Key);
                if (tag.Key == "email.kind")
                {
                    kind = (string?)tag.Value;
                }
                else if (tag.Key == "outcome")
                {
                    outcome = (string?)tag.Value;
                }
            }

            if (kind == _kind)
            {
                lock (Measurements)
                {
                    Measurements.Add((kind, outcome!, value, names));
                }
            }
        }

        public void Dispose() => _listener.Dispose();
    }

    [Fact]
    [Trait("AC", "AC-18.2")]
    public void The_counter_has_the_documented_name_and_unit()
    {
        Assert.Equal("CoreSuite.Email", MeteredEmailSender.MeterName);
        Assert.Equal("coresuite.email.messages", MeteredEmailSender.CounterName);
        using var listener = new MeterListener();
        Instrument? found = null;
        listener.InstrumentPublished = (instrument, _) =>
        {
            if (instrument.Meter.Name == MeteredEmailSender.MeterName)
            {
                found = instrument;
            }
        };
        listener.Start();
        _ = new MeteredEmailSender(new FakeSender(_ => false));

        // The meter is static, so it is published once the type is initialised (the line above) and the listener sees it.
        listener.RecordObservableInstruments();
        Assert.NotNull(found);
        Assert.Equal("coresuite.email.messages", found.Name);
        Assert.Equal("{message}", found.Unit);
        Assert.IsType<Counter<long>>(found);
    }

    [Fact]
    [Trait("AC", "AC-18.2")]
    public async Task A_direct_send_counts_sent_and_a_failed_one_counts_failed_and_rethrows()
    {
        const string kind = "TestDirect";
        using var capture = new Capture(kind);
        var sender = new MeteredEmailSender(new FakeSender(to => to.Contains("bad", StringComparison.Ordinal)));

        await sender.SendAsync(kind, "good@example.com", "s", "b", CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(kind, "bad@example.com", "s", "b", CancellationToken.None));

        Assert.Equal(
            [(kind, "sent", 1L), (kind, "failed", 1L)],
            capture.Measurements.Where(m => m.Value > 0).Select(m => (m.Kind, m.Outcome, m.Value)));
    }

    [Fact]
    [Trait("AC", "AC-18.2")]
    public async Task The_first_send_of_a_kind_creates_both_outcome_series_so_a_first_failure_is_a_visible_increase()
    {
        const string kind = "TestBothSeries";
        using var capture = new Capture(kind);
        var sender = new MeteredEmailSender(new FakeSender(_ => true));

        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(kind, "x@example.com", "s", "b", CancellationToken.None));

        Assert.Equal(
            [("failed", 1L), ("sent", 0L)],
            capture.Measurements.Select(m => (m.Outcome, m.Value)).OrderBy(m => m.Outcome, StringComparer.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-18.2")]
    public async Task A_cancelled_send_is_rethrown_and_counted_neither_sent_nor_failed()
    {
        const string kind = "TestCancelled";
        using var capture = new Capture(kind);
        var sender = new MeteredEmailSender(new CancellingSender());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sender.SendAsync(kind, "x@example.com", "s", "b", CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sender.SendBatchAsync([new BatchEmail(kind, "x@example.com", "s", "b")], CancellationToken.None));

        Assert.Empty(capture.Measurements);
    }

    private sealed class CancellingSender : IEmailSender
    {
        public Task SendAsync(string kind, string to, string subject, string body, CancellationToken ct, IReadOnlyList<EmailAttachment>? attachments = null, EmailSenderIdentity? identity = null) =>
            Task.FromCanceled(new CancellationToken(canceled: true));

        public Task<IReadOnlyList<BatchEmailResult>> SendBatchAsync(IReadOnlyList<BatchEmail> messages, CancellationToken ct) =>
            Task.FromCanceled<IReadOnlyList<BatchEmailResult>>(new CancellationToken(canceled: true));
    }

    [Fact]
    [Trait("AC", "AC-18.2")]
    public async Task A_batch_counts_each_message_by_its_result_and_no_label_carries_an_address()
    {
        const string kind = "TestBatch";
        using var capture = new Capture(kind);
        var sender = new MeteredEmailSender(new FakeSender(to => to.StartsWith("bad", StringComparison.Ordinal)));

        await sender.SendBatchAsync(
            [new BatchEmail(kind, "a@example.com", "s", "b"), new BatchEmail(kind, "bad@example.com", "s", "b"), new BatchEmail(kind, "c@example.com", "s", "b")],
            CancellationToken.None);

        Assert.Equal(2, capture.Measurements.Where(m => m.Outcome == "sent").Sum(m => m.Value));
        Assert.Equal(1, capture.Measurements.Where(m => m.Outcome == "failed").Sum(m => m.Value));
        Assert.All(capture.Measurements, m => Assert.Equal(["email.kind", "outcome"], m.TagNames));
    }

    [Fact]
    [Trait("AC", "AC-18.2")]
    public async Task A_batch_that_throws_counts_every_message_failed_and_rethrows()
    {
        const string kind = "TestBatchDown";
        using var capture = new Capture(kind);
        var sender = new MeteredEmailSender(new FakeSender(_ => false));

        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendBatchAsync(
            [new BatchEmail(kind, "throw@example.com", "s", "b"), new BatchEmail(kind, "x@example.com", "s", "b")], CancellationToken.None));

        Assert.Equal(2, capture.Measurements.Where(m => m.Outcome == "failed").Sum(m => m.Value));
        Assert.Equal(0, capture.Measurements.Where(m => m.Outcome == "sent").Sum(m => m.Value));
    }
}
