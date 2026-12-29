using System.Data.Common;
using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Features.DataExport;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Server.Kestrel.Transport.Sockets;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace CoreSuite.IntegrationTests;

/// <summary>The application over real Kestrel whose storage, limits and hooks each test sets.</summary>
internal sealed class ExportHost
{
    private readonly WebApplicationFactory<Program> _app;
    private readonly AfterRead _reads = new();
    private FaultyStorage _storage = new();
    private ExportLimits _limits = new();

    public ExportHost(ApiFactory factory)
    {
        _app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IFileStorageService>();
            services.AddTransient<IFileStorageService>(provider =>
            {
                _storage.Inner ??= new LocalFileStorageService(factory.StoragePath, provider.GetRequiredService<IFieldProtector>());
                return _storage;
            });
            services.RemoveAll<ExportLimits>();
            services.AddTransient(_ => _limits);
            services.RemoveAll<ExportRuntime>();
            services.AddTransient(provider => new ExportRuntime(
                provider.GetRequiredService<ExportSlots>(), _limits, provider.GetRequiredService<ExportTickets>(),
                provider.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping));
            services.AddSingleton<StartHook>();
            services.AddSingleton(_reads);
            services.RemoveAll<IDataExportMembers>();
            services.AddScoped<IDataExportMembers, HookedMembers>();
            services.ConfigureDbContext<HrDbContext>(options => options.AddInterceptors(_reads));
            // As the reader's: a small send buffer, so that a reader that stops reading is noticed on every system.
            services.Configure<SocketTransportOptions>(options => options.CreateBoundListenSocket = endpoint =>
            {
                var socket = SocketTransportOptions.CreateDefaultBoundListenSocket(endpoint);
                socket.SendBufferSize = 64 * 1024;
                return socket;
            });
        }));
        // A port the system chooses: this host lives as long as the factory, so it must not sit on the usual one.
        _app.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        _app.StartServer();
    }

    public WebApplicationFactory<Program> Use(FaultyStorage storage, ExportLimits limits)
    {
        (_storage, _limits, _reads.Once) = (storage, limits, null);
        var hook = _app.Services.GetRequiredService<StartHook>();
        (hook.AfterStart, hook.BeforeNotify, hook.BeforeMayExport) = (null, null, null);
        return _app;
    }
}

/// <summary>Runs something once, right after the list of exports was read from the database.</summary>
internal sealed class AfterRead : DbCommandInterceptor
{
    public Func<Task>? Once { get; set; }

    public override async ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        if (Once is { } hook && command.CommandText.Contains("data_exports", StringComparison.Ordinal))
        {
            Once = null;
            await hook();
        }

        return result;
    }
}
