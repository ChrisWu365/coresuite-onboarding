using CoreSuite.SharedKernel.Database;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The refusals and the password of the application role (AC-30.7, AC-30.14). They call the set-up the application runs at start
/// with a configuration of their own, against roles made for the test, so the shared application role is never touched.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DatabaseRoleSetupTests(ApiFactory factory)
{
    private static string NewRole() => $"rls_{Guid.NewGuid():N}"[..20];

    private static string NewPassword() => $"Pw1{Guid.NewGuid():N}";

    private IConfiguration ConfigFor(string role, string password, string? database = null) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["ConnectionStrings:Default"] = new NpgsqlConnectionStringBuilder(factory.OwnerConnectionStringFor(database)) { Username = role, Password = password }.ConnectionString,
        ["ConnectionStrings:Owner"] = factory.OwnerConnectionStringFor(database),
    }).Build();

    private async Task CreateRoleAsync(string role, string password, string options, params string[] more)
    {
        await using var owner = await factory.OpenOwnerAsync();
        await RowSecurityKit.ExecuteAsync(owner, $"CREATE ROLE {role} LOGIN {options} PASSWORD '{password}'");
        foreach (var statement in more)
        {
            await RowSecurityKit.ExecuteAsync(owner, statement);
        }
    }

    private async Task<string> FlagsAsync(string role)
    {
        await using var owner = await factory.OpenOwnerAsync();
        return (await TenantMigrationKit.StringsAsync(owner,
            $"SELECT concat_ws(',', rolsuper, rolbypassrls, rolcreatedb) FROM pg_roles WHERE rolname = '{role}'")).Single();
    }

    private async Task LoginAsync(string role, string password, string? database = null)
    {
        var login = new NpgsqlConnectionStringBuilder(factory.OwnerConnectionStringFor(database)) { Username = role, Password = password, Pooling = false };
        await using var connection = new NpgsqlConnection(login.ConnectionString);
        await connection.OpenAsync();
    }

    // The message names the setting and nothing of its value; the role stays as it was and keeps its own password.
    private async Task AssertRefusedAsync(string role, string password, IConfiguration config, string? database = null)
    {
        var flags = await FlagsAsync(role);
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseRoleSetup.PrepareAsync(config));
        Assert.Contains("ConnectionStrings:Default", refused.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(role, refused.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(password, refused.Message, StringComparison.Ordinal);
        Assert.Equal(flags, await FlagsAsync(role));
        await LoginAsync(role, password, database);
    }

    [Fact]
    [Trait("AC", "AC-30.7")]
    public async Task A_superuser_is_refused_and_not_demoted()
    {
        var (role, password) = (NewRole(), NewPassword());
        await CreateRoleAsync(role, password, "SUPERUSER");
        await AssertRefusedAsync(role, password, ConfigFor(role, NewPassword()));
    }

    [Fact]
    [Trait("AC", "AC-30.7")]
    public async Task A_role_with_BYPASSRLS_is_refused_and_not_changed()
    {
        var (role, password) = (NewRole(), NewPassword());
        await CreateRoleAsync(role, password, "BYPASSRLS CREATEDB");
        await AssertRefusedAsync(role, password, ConfigFor(role, NewPassword()));
    }

    [Fact]
    [Trait("AC", "AC-30.7")]
    public async Task The_owner_itself_and_a_member_of_the_owner_are_refused()
    {
        var owner = new NpgsqlConnectionStringBuilder(factory.OwnerConnectionString);
        var config = ConfigFor(owner.Username!, owner.Password!);
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseRoleSetup.PrepareAsync(config));
        Assert.Contains("ConnectionStrings:Default", refused.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(owner.Password!, refused.Message, StringComparison.Ordinal);

        var (member, password) = (NewRole(), NewPassword());
        await CreateRoleAsync(member, password, "CREATEDB", $"GRANT {owner.Username} TO {member}");
        await AssertRefusedAsync(member, password, ConfigFor(member, NewPassword()));
    }

    [Fact]
    [Trait("AC", "AC-30.7")]
    public async Task The_owner_of_the_tables_is_refused_and_not_changed()
    {
        var (role, password) = (NewRole(), NewPassword());
        var database = $"owned_{Guid.NewGuid():N}";
        await using (var admin = await factory.OpenOwnerAsync())
        {
            await RowSecurityKit.ExecuteAsync(admin, $"CREATE DATABASE {database}");
        }

        try
        {
            await CreateRoleAsync(role, password, "CREATEDB");
            await using (var scratch = await factory.OpenOwnerAsync(database))
            {
                await RowSecurityKit.ExecuteAsync(scratch, $"CREATE SCHEMA hr; CREATE TABLE hr.sites (id int); ALTER TABLE hr.sites OWNER TO {role}");
            }

            await AssertRefusedAsync(role, password, ConfigFor(role, NewPassword(), database), database);
        }
        finally
        {
            await using var admin = await factory.OpenOwnerAsync();
            await RowSecurityKit.ExecuteAsync(admin, $"DROP DATABASE IF EXISTS {database} WITH (FORCE)");
        }
    }

    [Theory]
    [Trait("AC", "AC-30.7")]
    [InlineData("SUPERUSER")]
    [InlineData("BYPASSRLS")]
    public async Task A_member_of_a_superuser_or_BYPASSRLS_role_is_refused_and_not_changed(string privilege)
    {
        // The member itself is plain, but it can SET ROLE to a role that ignores row-level security.
        var (parent, role, password) = (NewRole(), NewRole(), NewPassword());
        await CreateRoleAsync(parent, NewPassword(), privilege);
        await CreateRoleAsync(role, password, "NOINHERIT", $"GRANT {parent} TO {role}");
        await AssertRefusedAsync(role, password, ConfigFor(role, NewPassword()));
    }

    [Theory]
    [Trait("AC", "AC-30.7")]
    [InlineData("hr")]
    [InlineData("identity")]
    public async Task The_owner_of_a_schema_of_the_application_is_refused_and_not_changed(string schema)
    {
        var (role, password) = (NewRole(), NewPassword());
        var database = $"owned_{Guid.NewGuid():N}";
        await using (var admin = await factory.OpenOwnerAsync())
        {
            await RowSecurityKit.ExecuteAsync(admin, $"CREATE DATABASE {database}");
        }

        try
        {
            await CreateRoleAsync(role, password, "CREATEDB");
            await using (var scratch = await factory.OpenOwnerAsync(database))
            {
                // No table at all: the schema's owner can still create tables and switch row-level security off on them.
                await RowSecurityKit.ExecuteAsync(scratch, $"CREATE SCHEMA {schema} AUTHORIZATION {role}");
            }

            await AssertRefusedAsync(role, password, ConfigFor(role, NewPassword(), database), database);
        }
        finally
        {
            await using var admin = await factory.OpenOwnerAsync();
            await RowSecurityKit.ExecuteAsync(admin, $"DROP DATABASE IF EXISTS {database} WITH (FORCE)");
        }
    }

    [Fact]
    [Trait("AC", "AC-30.7")]
    public async Task A_missing_setting_stops_start_up_and_names_the_setting()
    {
        var onlyOwner = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Owner"] = factory.OwnerConnectionString }).Build();
        var onlyDefault = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Default"] = factory.AppConnectionString() }).Build();

        Assert.Contains("ConnectionStrings:Default", (await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseRoleSetup.PrepareAsync(onlyOwner))).Message, StringComparison.Ordinal);
        Assert.Contains("ConnectionStrings:Owner", (await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseRoleSetup.PrepareAsync(onlyDefault))).Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-30.14")]
    public async Task A_changed_password_is_set_at_the_next_start_and_the_old_one_no_longer_works()
    {
        var (role, first, second) = (NewRole(), NewPassword(), NewPassword());

        await DatabaseRoleSetup.PrepareAsync(ConfigFor(role, first));
        await LoginAsync(role, first);

        await DatabaseRoleSetup.PrepareAsync(ConfigFor(role, second));
        await LoginAsync(role, second);
        var refused = await Assert.ThrowsAsync<PostgresException>(() => LoginAsync(role, first));
        Assert.Equal(PostgresErrorCodes.InvalidPassword, refused.SqlState);
        // The same password again changes nothing and still works (a start is repeatable).
        await DatabaseRoleSetup.PrepareAsync(ConfigFor(role, second));
        await LoginAsync(role, second);
        Assert.Equal("f,f,f", await FlagsAsync(role));
    }

    // Npgsql normalises the password with NFKC (full-width letters, superscripts, decomposed accents, a no-break space) before it logs in,
    // so the verifier has to be made from the normalised form: with the raw bytes such a password could never log in.
    [Fact]
    [Trait("AC", "AC-30.14")]
    public async Task A_password_that_NFKC_changes_still_logs_in_through_Npgsql()
    {
        var (role, password) = (NewRole(), $"Pw1\uFF21\uFF22\uFF23x\u00B2e\u0301\u00A0{Guid.NewGuid():N}");
        Assert.False(password.IsNormalized(System.Text.NormalizationForm.FormKC));

        await DatabaseRoleSetup.PrepareAsync(ConfigFor(role, password));

        await LoginAsync(role, password);
    }
}
