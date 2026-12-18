using OrderFlow.SharedInfrastructure.Testing;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using OrderFlow.SharedInfrastructure.Configuration;

namespace Payments.Tests;

[TestClass]
public class PaymentsTestHost
{
    private static Process? _process;
    private static TestProcessJob? _processJob;
    private static string _connectionString = null!;
    internal static HttpClient Api { get; private set; } = null!;

    [AssemblyInitialize]
    public static async Task Initialize(TestContext context)
    {
        using var cancellation = new CancellationTokenSource(TestServiceDebugging.AllowDebuggerTime(TimeSpan.FromSeconds(30)));
        var token = cancellation.Token;
        var settings = new ConfigurationBuilder()
            .AddSharedUserSecrets()
            .AddUserSecrets<PaymentsTestHost>()
            .AddEnvironmentVariables()
            .Build();
        if (!Uri.TryCreate(settings["TestSettings:PaymentsApiUrl"], UriKind.Absolute, out var address)
            || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps)
            || !address.IsLoopback || address.Port <= 0 || address.IsDefaultPort
            || address.AbsolutePath != "/" || address.Query.Length != 0
            || address.Fragment.Length != 0 || address.UserInfo.Length != 0)
        {
            throw new InvalidOperationException(
                "Set TestSettings:PaymentsApiUrl to a loopback HTTP or HTTPS base URL with a dedicated port.");
        }

        if (IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()
            .Any(listener => listener.Port == address.Port))
        {
            throw new InvalidOperationException($"The configured Payments test port {address.Port} is already in use.");
        }

        var configuredConnection = settings.GetConnectionString("Payments")
            ?? throw new InvalidOperationException("Set ConnectionStrings:Payments for the Payments integration tests.");
        _connectionString = new SqlConnectionStringBuilder(configuredConnection)
        {
            InitialCatalog = "Payments"
        }.ConnectionString;

        await using (var connection = await OpenAsync(token))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT TOP (0) PaymentId, PaymentDesc, PaymentAmt, Status FROM dbo.Payments";
            await command.ExecuteNonQueryAsync(token);
        }

        Api = new HttpClient { BaseAddress = address, Timeout = TestServiceDebugging.AllowDebuggerTime(TimeSpan.FromSeconds(10)) };

        try
        {
            var root = FindRepositoryRoot();
            var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
            var start = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = root,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var argument in new[]
            {
                "run", "--no-build", "--no-launch-profile", "--configuration", configuration,
                "--project", "src/OrderFlow.Payments/OrderFlow.Payments.csproj"
            })
            {
                start.ArgumentList.Add(argument);
            }

            TestServiceDebugging.Configure(start);
            start.Environment["ASPNETCORE_URLS"] = address.GetLeftPart(UriPartial.Authority);
            start.Environment["DOTNET_ENVIRONMENT"] = "Development";
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
            start.Environment["ConnectionStrings__Payments"] = _connectionString;
            if (OperatingSystem.IsWindows())
                _processJob = new TestProcessJob();

            _process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Payments.");
            _processJob?.Add(_process);
            _process.BeginOutputReadLine();
            _process.BeginErrorReadLine();

            while (!token.IsCancellationRequested)
            {
                if (_process.HasExited)
                    throw new InvalidOperationException($"Payments exited during startup with code {_process.ExitCode}.");

                try
                {
                    using var probe = await Api.GetAsync("api/v1/payments", token);
                    if (probe.StatusCode == HttpStatusCode.MethodNotAllowed)
                        return;
                }
                catch (HttpRequestException)
                {
                    // Kestrel may still be starting.
                }

                await Task.Delay(TimeSpan.FromMilliseconds(200), token);
            }
        }
        catch
        {
            await Cleanup();
            throw;
        }
    }

    [AssemblyCleanup]
    public static async Task Cleanup()
    {
        Api?.Dispose();
        var job = _processJob;
        _processJob = null;
        var process = _process;
        _process = null;

        try
        {
            if (process is null)
                return;

            using (process)
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);

                using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await process.WaitForExitAsync(cancellation.Token);
            }
        }
        finally
        {
            job?.Dispose();
        }
    }

    internal static async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqlConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
            directory is not null;
            directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "OrderFlow.slnx")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("Could not find OrderFlow.slnx.");
    }
}