using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.Logging;

namespace CoreSuite.UnitTests;

/// <summary>The account email queue and its one sender (slice 32): a failing send never stops the host or the emails behind it.</summary>
public class AccountEmailWorkerTests
{
    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }

    private sealed class ScriptedSender(Func<string, Exception?> failure) : IEmailSender
    {
        public List<string> Sent { get; } = [];

        public Task SendAsync(string kind, string to, string subject, string body, CancellationToken ct, IReadOnlyList<EmailAttachment>? attachments = null, EmailSenderIdentity? identity = null)
        {
            if (failure(to) is { } error)
            {
                throw error;
            }

            Sent.Add(to);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<BatchEmailResult>> SendBatchAsync(IReadOnlyList<BatchEmail> messages, CancellationToken ct) =>
            throw new NotSupportedException();
    }

    [Fact]
    [Trait("AC", "AC-32.2")]
    public async Task A_send_that_times_out_is_logged_without_the_address_and_the_next_email_still_goes_out()
    {
        var channel = new AccountEmailChannel(new ListLogger<AccountEmailChannel>());
        var log = new ListLogger<AccountEmailWorker>();
        // A Resend timeout surfaces as TaskCanceledException although nobody asked the host to stop.
        var sender = new ScriptedSender(to => to == "slow@coresuite.test" ? new TaskCanceledException("The request timed out.") : null);
        using var worker = new AccountEmailWorker(channel, sender, log);
        channel.Enqueue(new AccountEmail(AccountEmailKinds.PasswordReset, "slow@coresuite.test", "s", "b"));
        channel.Enqueue(new AccountEmail(AccountEmailKinds.PasswordReset, "next@coresuite.test", "s", "b"));

        await worker.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => sender.Sent.Count == 1);
        var task = worker.ExecuteTask!;
        await worker.StopAsync(CancellationToken.None);

        Assert.Equal(["next@coresuite.test"], sender.Sent);
        Assert.True(task.IsCompletedSuccessfully, $"The worker ended as {task.Status}.");
        var entry = Assert.Single(log.Messages);
        Assert.Contains("PasswordReset", entry);
        Assert.Contains(nameof(TaskCanceledException), entry);
        Assert.DoesNotContain("slow@coresuite.test", entry);
    }

    [Fact]
    [Trait("AC", "AC-32.2")]
    public void A_full_queue_drops_the_email_and_logs_its_kind_without_the_address()
    {
        var log = new ListLogger<AccountEmailChannel>();
        var channel = new AccountEmailChannel(log);
        for (var count = 0; count < AccountEmailChannel.Capacity; count++)
        {
            channel.Enqueue(new AccountEmail(AccountEmailKinds.PasswordChanged, $"member{count}@coresuite.test", "s", "b"));
        }

        Assert.Empty(log.Messages);
        channel.Enqueue(new AccountEmail(AccountEmailKinds.PasswordReset, "overflow@coresuite.test", "s", "b"));

        var entry = Assert.Single(log.Messages);
        Assert.Contains("PasswordReset", entry);
        Assert.DoesNotContain("overflow@coresuite.test", entry);
        Assert.Equal(AccountEmailChannel.Capacity, Drain(channel));
    }

    private static int Drain(AccountEmailChannel channel)
    {
        var count = 0;
        while (channel.Reader.TryRead(out _))
        {
            count++;
        }

        return count;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
    }
}
