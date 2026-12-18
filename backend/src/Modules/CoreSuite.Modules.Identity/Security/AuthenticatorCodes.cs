using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>Checks authenticator codes against the clock and makes sure each step is accepted once (AC-38.5).</summary>
public sealed class AuthenticatorCodes(IdentityDbContext db, [FromKeyedServices(AuthenticatorCodes.ClockKey)] TimeProvider clock)
{
    /// <summary>
    /// The key of the clock that decides which 30-second step it is. It is its own registration so a test can give every sign-in a fresh
    /// step without moving the clock that ages tokens, cookies and links.
    /// </summary>
    public const string ClockKey = "authenticator-clock";

    public long? FindStep(string base32Key, string code) => Totp.FindStep(base32Key, code, clock.GetUtcNow());

    /// <summary>
    /// True for the one request that moves the user's last accepted step forward to <paramref name="step"/>. The decision is one
    /// conditional UPDATE in the database (<c>last_step &lt; step</c>, rows affected): of two requests presenting the same code at the
    /// same moment, the second finds the step already taken.
    /// </summary>
    public async Task<bool> AcceptAsync(Guid userId, long step)
    {
        if (await MoveForwardAsync(userId, step))
        {
            return true;
        }

        // Either the step is taken, or the user has no row yet (the first code ever accepted).
        return !await db.AuthenticatorSteps.AnyAsync(row => row.UserId == userId) && await InsertAsync(userId, step);
    }

    /// <summary>
    /// Sets the step when the key changes (set-up, move): the code that proved the new key must not be used again, and a code of the old
    /// key's step must not make the new key's first code look reused.
    /// </summary>
    public async Task SetStepAsync(Guid userId, long step)
    {
        var changed = await db.AuthenticatorSteps.Where(row => row.UserId == userId).ExecuteUpdateAsync(set => set.SetProperty(row => row.LastStep, step));
        if (changed == 0 && !await InsertAsync(userId, step))
        {
            await db.AuthenticatorSteps.Where(row => row.UserId == userId).ExecuteUpdateAsync(set => set.SetProperty(row => row.LastStep, step));
        }
    }

    private async Task<bool> MoveForwardAsync(Guid userId, long step) =>
        await db.AuthenticatorSteps.Where(row => row.UserId == userId && row.LastStep < step).ExecuteUpdateAsync(set => set.SetProperty(row => row.LastStep, step)) == 1;

    /// <summary>
    /// Inserts the first row. When another request inserted it first, the primary key refuses and the step is offered once more to the
    /// conditional update, so the loser of the race is accepted only if its step is the later one.
    /// </summary>
    private async Task<bool> InsertAsync(Guid userId, long step)
    {
        var row = AuthenticatorStep.Create(userId, step);
        db.AuthenticatorSteps.Add(row);
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.Entry(row).State = EntityState.Detached;
            return await MoveForwardAsync(userId, step);
        }
    }
}
