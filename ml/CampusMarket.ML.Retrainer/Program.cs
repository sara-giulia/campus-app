using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.ML.Retraining;
using CampusMarket.ML.Retrainer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// The worker of .github/workflows/retrain.yml:
//   CampusMarket.ML.Retrainer --run <runId>                  runs the Queued run (Running, stages, versions, audit)
//   CampusMarket.ML.Retrainer --fail <runId> [--reason <text>] fails the run if it is still open (job cancelled/crashed)
// The database comes from ConnectionStrings__CampusMarket or from NEON_DATABASE_URL (a postgresql:// URL); it is never
// printed. Exit codes: 0 Succeeded (or nothing to fail), 1 the run Failed or Interrupted, 2 wrong arguments or no
// database, 3 the run was not Queued (nothing done).
// CLI tool: the console lines are part of its output (asserted by RetrainerConsoleTests) and go to the Actions
// log; Console on purpose. See CONTRIBUTING.md, "Code smells: documented decisions".

var mode = args.Length >= 2 ? args[0] : string.Empty;
if (mode is not ("--run" or "--fail") || !Guid.TryParse(args[1], out var runId))
{
    await Console.Error.WriteLineAsync("Usage: CampusMarket.ML.Retrainer --run <runId> | --fail <runId> [--reason <text>]");
    return 2;
}

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    ContentRootPath = AppContext.BaseDirectory
});

var connectionString = DatabaseUrl.ToConnectionString(
    builder.Configuration.GetConnectionString("CampusMarket") ?? builder.Configuration["NEON_DATABASE_URL"]);
if (connectionString is null)
{
    await Console.Error.WriteLineAsync("No database: set ConnectionStrings__CampusMarket or NEON_DATABASE_URL.");
    return 2;
}

builder.Configuration["ConnectionStrings:CampusMarket"] = connectionString;
builder.Services.AddRetrainingWorker(builder.Configuration);

using var host = builder.Build();
var runner = host.Services.GetRequiredService<RetrainingRunner>();

// Ctrl+C or SIGTERM (the job is cancelled): the runner marks the run Interrupted between two steps.
using var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stopping.Cancel();
};
using var sigterm = System.Runtime.InteropServices.PosixSignalRegistration.Create(
    System.Runtime.InteropServices.PosixSignal.SIGTERM,
    context =>
    {
        context.Cancel = true;
        stopping.Cancel();
    });

if (mode == "--fail")
{
    var reasonIndex = Array.IndexOf(args, "--reason");
    var reason = reasonIndex >= 0 && reasonIndex + 1 < args.Length
        ? args[reasonIndex + 1]
        : "The retraining workflow ended without finishing the run.";
    var failed = await runner.FailIfOpenAsync(runId, reason, CancellationToken.None);
    Console.WriteLine(failed ? $"Run {runId} marked Failed." : $"Run {runId} was not open; nothing to do.");
    return 0;
}

var status = await runner.RunAsync(runId, stopping.Token);
Console.WriteLine($"Run {runId}: {status?.ToString() ?? "not queued, nothing done"}.");
return status switch
{
    RetrainingRunStatus.Succeeded => 0,
    null => 3,
    _ => 1
};
