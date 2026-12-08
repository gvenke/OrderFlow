using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using OrderFlow.SharedContracts.Events;
using Microsoft.Extensions.Configuration;

namespace OrderFlow.IntegrationTests;

internal class IntegrationTestResources : IDisposable
{
    private const string VirtualHost = "orderflow-test";
    private FileStream? _runLock;
    private readonly HttpClient _management;
    private readonly string _brokerUser;
    private readonly string _brokerPassword;
    private readonly string _brokerHost;
    private static List<Func<Task>> _cleanupTasks = new();

    public IntegrationTestResources(IConfiguration settings)
    {
        if (settings["RabbitMq:VirtualHost"] != VirtualHost)
            throw new InvalidOperationException($"Set RabbitMq:VirtualHost to '{VirtualHost}' in the test configuration.");

        OrdersConnectionString = Required(settings, "ConnectionStrings:OrderFlow");
        InventoryConnectionString = Required(settings, "ConnectionStrings:Inventory");
        SagaConnectionString = Required(settings, "ConnectionStrings:SagaOrchestrator");
        _brokerHost = settings["RabbitMq:Host"] ?? "localhost";
        _brokerUser = Required(settings, "RabbitMq:Username");
        _brokerPassword = Required(settings, "RabbitMq:Password");
        var managementUser = settings["RabbitMq:ManagementUsername"] ?? _brokerUser;
        var managementPassword = settings["RabbitMq:ManagementPassword"] ?? _brokerPassword;
        var managementUrl = settings["RabbitMq:ManagementUrl"]
            ?? new UriBuilder("http", _brokerHost, 15672).Uri.AbsoluteUri;
        _management = new HttpClient
        {
            BaseAddress = new Uri(managementUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(60)
        };
        _management.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{managementUser}:{managementPassword}")));
    }

    public string OrdersConnectionString { get; }
    public string InventoryConnectionString { get; }
    public string SagaConnectionString { get; }

    public async Task PrepareAsync()
    {
        // Hold the lock through teardown to prevent overlapping runs on this machine.
        var lockPath = Path.Combine(Path.GetTempPath(), "orderflow-test-vhost.lock");
        _runLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        // Queue purges remove ready messages. Active consumers can still hold unacknowledged deliveries.
        var connections = await _management.GetFromJsonAsync<JsonElement>($"api/vhosts/{VirtualHost}/connections");
        if (connections.GetArrayLength() != 0)
            throw new InvalidOperationException($"Stop the services connected to '{VirtualHost}' before running the suite.");

        // Purge message contents while keeping queues, exchanges, and bindings in place.
        var queues = await _management.GetFromJsonAsync<JsonElement>($"api/queues/{VirtualHost}");
        foreach (var queue in queues.EnumerateArray())
        {
            var name = Uri.EscapeDataString(queue.GetProperty("name").GetString()!);
            using var response = await _management.DeleteAsync($"api/queues/{VirtualHost}/{name}/contents");
            response.EnsureSuccessStatusCode();
        }
    }

    public async Task PublishPaymentAuthorizedAsync(PaymentAuthorized message)
    {
        var messageType = "urn:message:OrderFlow.SharedContracts.Events:PaymentAuthorized";
        var envelope = JsonSerializer.Serialize(new
        {
            messageId = Guid.NewGuid(),
            messageType = new[] { messageType },
            message
        }, JsonSerializerOptions.Web);
        var exchange = Uri.EscapeDataString("OrderFlow.SharedContracts.Events:PaymentAuthorized");
        using var response = await _management.PostAsJsonAsync($"api/exchanges/{VirtualHost}/{exchange}/publish", new
        {
            properties = new { content_type = "application/vnd.masstransit+json" },
            routing_key = "",
            payload = envelope,
            payload_encoding = "string"
        });
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        if (!result.GetProperty("routed").GetBoolean())
            throw new InvalidOperationException("The payment authorization event was not routed.");
    }

    public async Task ObservePaymentSagaAsync(string queue)
    {
        using var create = await _management.PutAsJsonAsync($"api/queues/{VirtualHost}/{queue}",
            new { durable = false, auto_delete = false, arguments = new Dictionary<string, int> { ["x-expires"] = 120_000 } });
        create.EnsureSuccessStatusCode();

        var exchange = Uri.EscapeDataString(OrderFlow.SharedContracts.Constants.Constants.Saga);
        using var bind = await _management.PostAsJsonAsync($"api/bindings/{VirtualHost}/e/{exchange}/q/{queue}",
            new { routing_key = "", arguments = new Dictionary<string, object>() });
        bind.EnsureSuccessStatusCode();
    }

    public async Task<bool> ReadAuthorizationRequestAsync(string queue, Guid correlationId)
    {
        using var response = await _management.PostAsJsonAsync($"api/queues/{VirtualHost}/{queue}/get",
            new { count = 100, ackmode = "ack_requeue_false", encoding = "auto", truncate = 100_000 });
        response.EnsureSuccessStatusCode();
        var deliveries = await response.Content.ReadFromJsonAsync<JsonElement>();
        foreach (var delivery in deliveries.EnumerateArray())
        {
            using var envelope = JsonDocument.Parse(delivery.GetProperty("payload").GetString()!);
            var root = envelope.RootElement;
            if (root.GetProperty("messageType").EnumerateArray().Any(type => type.GetString() == "urn:message:OrderFlow.SharedContracts.Events:AuthorizePayment") &&
                root.GetProperty("message").GetProperty("correlationId").GetGuid() == correlationId)
            {
                return true;
            }
        }

        return false;
    }

    public async Task DeleteObservationQueueAsync(string queue)
    {
        using var response = await _management.DeleteAsync($"api/queues/{VirtualHost}/{queue}");
        if (response.StatusCode != System.Net.HttpStatusCode.NotFound)
            response.EnsureSuccessStatusCode();
    }

    public void Configure(ProcessStartInfo startInfo)
    {
        startInfo.Environment["ConnectionStrings__OrderFlow"] = OrdersConnectionString;
        startInfo.Environment["ConnectionStrings__Inventory"] = InventoryConnectionString;
        startInfo.Environment["ConnectionStrings__SagaOrchestrator"] = SagaConnectionString;
        startInfo.Environment["RabbitMq__Host"] = _brokerHost;
        startInfo.Environment["RabbitMq__Username"] = _brokerUser;
        startInfo.Environment["RabbitMq__Password"] = _brokerPassword;
        startInfo.Environment["RabbitMq__VirtualHost"] = VirtualHost;
        // Each child service selects its EF schema when it starts.
        startInfo.Environment["Testing__Enabled"] = "true";
    }

    public void Dispose()
    {
        _management.Dispose();
        _runLock?.Dispose();
    }

    private static string Required(IConfiguration settings, string key) =>
        settings[key] ?? throw new InvalidOperationException($"Missing integration test setting '{key}'.");

    internal static void AddCleanupTask(Func<Task> action)
    {
        _cleanupTasks.Add(action);
    }

    internal static void ClearCleanupTasks() {
        _cleanupTasks.Clear();
    }

    internal static IEnumerable<Func<Task>> GetCleanupTasks() => _cleanupTasks;

}