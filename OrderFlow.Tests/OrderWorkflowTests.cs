using OrderFlow.SharedInfrastructure.Testing;
using System.Data;
using System.Net;
using System.Net.Http.Json;
using OrderFlow.SharedContracts.Events;
using OrderFlow.SharedContracts.Requests;
using OrderFlow.SharedContracts.Responses;
using OrderFlow.IntegrationTests;

[assembly: DoNotParallelize]

namespace OrderFlow.Tests;

[TestClass]
[TestCategory("Integration")]
public class OrderWorkflowTests : IntegrationTestBase
{
    public TestContext TestContext { get; set; } = null!;

    // Keep fixtures across test instances so assembly cleanup can settle orders before stopping the services.
    private static readonly Dictionary<int, Guid> CreatedOrders = new();
    private static readonly HashSet<Guid> StockFixtures = new();
    private static readonly HttpClient Api = new()
    {
        BaseAddress = new Uri(IntegrationTestSetup.ApiAddress, "/api/v1/orders/"),
        Timeout = TestServiceDebugging.AllowDebuggerTime(TimeSpan.FromSeconds(15))
    };

    [TestMethod]
    public async Task CreatedOrderCanBeListedAndCancelled()
    {
        var productId = await SeedStockAsync(1);
        var order = await CreateOrderAsync(productId, 1, 24.97m);
        var saved = await GetOrderAsync(order.Id);
        Assert.AreEqual(productId, saved.ProductId);
        Assert.AreEqual(1, saved.Quantity);
        var orders = await Api.GetFromJsonAsync<GetOrderResponse[]>("");
        Assert.IsNotNull(orders);
        Assert.IsNotNull(Array.Find(orders, item => item.Id == order.Id));
        await CancelAsync(order.Id);
        await WaitForAsync("Cancelled", async () => (await GetOrderAsync(order.Id)).Status);
    }

    [TestMethod]
    public async Task InvalidCreateReturnsBadRequest()
    {
        using var response = await Api.PostAsJsonAsync("", new CreateOrderRequest(Guid.Empty, 0, 0));
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    public async Task MockAuthorizationWebhookStartsPaymentAndReservesInventory()
    {
        await IntegrationTestSetup.RunWithPaymentsAsync(TestContext, async payments =>
        {
            var productId = await SeedStockAsync(1);
            var order = await CreateOrderAsync(productId, 1, 24.97m);
            var correlationId = await GetCorrelationIdAsync(order.Id);
            await WaitForOrderStateAsync(correlationId, "AwaitingPayment");

            var providerPaymentId = $"test-{correlationId:N}";
            await PostMockAuthorizationAsync(payments, new
            {
                correlationId,
                authorized = true,
                providerPaymentId,
                amount = 12.34m,
                currency = "USD",
                captureBefore = DateTimeOffset.UtcNow.AddHours(1)
            });

            await WaitForOrderStateAsync(correlationId, "ReadyForShipping");
            Assert.AreEqual("Processing", (await GetOrderAsync(order.Id)).Status);
            Assert.AreEqual("Authorized", await ReadPaymentStateAsync(correlationId));
            Assert.AreEqual(providerPaymentId, await ReadAsync<string>("SagaOrchestrator",
                "SELECT ProviderPaymentId FROM test.PaymentSagaStates WHERE CorrelationId = @id", correlationId));
            Assert.AreEqual("Allocated", await ReadAsync<string>("Inventory",
                "SELECT CurrentState FROM InventorySagaStates WHERE CorrelationId = @id", correlationId));
            Assert.AreEqual("Reserved", await ReservationStatusAsync(correlationId));
            Assert.AreEqual(0, await AvailableStockAsync(productId));

            await CancelAsync(order.Id);
            await WaitForAsync("Cancelled", async () => (await GetOrderAsync(order.Id)).Status);
            Assert.AreEqual("Released", await ReservationStatusAsync(correlationId));
        });
    }

    [TestMethod]
    public async Task MockAuthorizationRejectionWebhookFinalizesOrderWithoutStartingPaymentOrInventory()
    {
        await IntegrationTestSetup.RunWithPaymentsAsync(TestContext, async payments =>
        {
            var productId = await SeedStockAsync(1);
            var order = await CreateOrderAsync(productId, 1, 24.97m);
            var correlationId = await GetCorrelationIdAsync(order.Id);
            await WaitForOrderStateAsync(correlationId, "AwaitingPayment");

            await PostMockAuthorizationAsync(payments, new
            {
                correlationId,
                authorized = false,
                reason = "Declined by mock provider"
            });

            await WaitForAsync("Failed", async () => (await GetOrderAsync(order.Id)).Status);
            Assert.IsNull(await ReadAsync<string>("SagaOrchestrator",
                "SELECT CurrentState FROM test.OrderSagaStates WHERE CorrelationId = @id", correlationId));
            Assert.IsNull(await ReadPaymentStateAsync(correlationId));
            Assert.IsNull(await ReadAsync<string>("Inventory",
                "SELECT CurrentState FROM InventorySagaStates WHERE CorrelationId = @id", correlationId));
            Assert.IsNull(await ReservationStatusAsync(correlationId));
            Assert.AreEqual(1, await AvailableStockAsync(productId));
        });
    }

    private static async Task PostMockAuthorizationAsync<T>(HttpClient payments, T payload)
    {
        using var response = await payments.PostAsJsonAsync("api/v1/payments/authorize/mock", payload);
        Assert.AreEqual(HttpStatusCode.Accepted, response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task RejectedAuthorizationFailsWithoutAllocatingInventory()
    {
        var broker = RequireLocalBroker();
        var productId = await SeedStockAsync(1);
        var order = await CreateOrderAsync(productId, 1, 24.97m);
        var id = await GetCorrelationIdAsync(order.Id);
        await WaitForOrderStateAsync(id, "AwaitingPayment");

        await broker.PublishAsync(new PaymentAuthorizationFailed(id, "Declined"));
        await WaitForAsync("Failed", async () => (await GetOrderAsync(order.Id)).Status);

        Assert.IsNull(await ReservationStatusAsync(id));
        Assert.AreEqual(1, await AvailableStockAsync(productId));
        Assert.IsNull(await ReadAsync<string>("SagaOrchestrator",
            "SELECT CurrentState FROM test.PaymentSagaStates WHERE CorrelationId = @id", id));
    }

    [TestMethod]
    public async Task StockUpdateRetriesAllocationAfterAuthorization()
    {
        var broker = RequireLocalBroker();
        var productId = await SeedStockAsync(1);
        await SeedCatalogProductAsync(productId);
        var order = await CreateOrderAsync(productId, 2, 24.97m);
        var id = await GetCorrelationIdAsync(order.Id);
        await WaitForOrderStateAsync(id, "AwaitingPayment");
        Assert.IsNull(await ReservationStatusAsync(id));

        await AuthorizeAsync(broker, id);
        await WaitForAsync("Rejected", () => ReservationStatusAsync(id));
        Assert.AreEqual("AwaitingInventory", (await GetOrderAsync(order.Id)).Status);
        await WaitForAsync("AwaitingInventory", () => ReadAsync<string>("Inventory",
            "SELECT CurrentState FROM InventorySagaStates WHERE CorrelationId = @id", id));

        using var inventory = new HttpClient { BaseAddress = IntegrationTestSetup.InventoryAddress };
        var unknownProductId = Guid.NewGuid();
        using var invalidUpdate = await inventory.PutAsJsonAsync("/api/v1/inventory", new[]
        {
            new UpdateInventoryRequest(productId, 2),
            new UpdateInventoryRequest(unknownProductId, 2)
        });
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidUpdate.StatusCode);
        Assert.AreEqual(1, await AvailableStockAsync(productId));
        Assert.AreEqual("Rejected", await ReservationStatusAsync(id));

        using var update = await inventory.PutAsJsonAsync("/api/v1/inventory", new[] { new UpdateInventoryRequest(productId, 2) });
        Assert.AreEqual(HttpStatusCode.NoContent, update.StatusCode, await update.Content.ReadAsStringAsync());
        await WaitForOrderStateAsync(id, "ReadyForShipping");
        Assert.AreEqual("Processing", (await GetOrderAsync(order.Id)).Status);
        Assert.AreEqual("Reserved", await ReservationStatusAsync(id));
        Assert.AreEqual(1, await AvailableStockAsync(productId));

        await CancelAsync(order.Id);
        await AcknowledgePaymentSettlementAsync(broker, id);
        await WaitForAsync("Cancelled", async () => (await GetOrderAsync(order.Id)).Status);
        Assert.AreEqual("Released", await ReservationStatusAsync(id));
        Assert.AreEqual(3, await AvailableStockAsync(productId));
        Assert.IsNull(await ReadAsync<string>("Inventory",
            "SELECT CurrentState FROM InventorySagaStates WHERE CorrelationId = @id", id));
    }

    [TestMethod]
    public async Task CancellingWhileAwaitingInventorySettlesPaymentAndCancelsOrder()
    {
        var broker = RequireLocalBroker();
        var productId = await SeedStockAsync(0);
        var order = await CreateOrderAsync(productId, 1, 24.97m);
        var id = await GetCorrelationIdAsync(order.Id);

        await WaitForOrderStateAsync(id, "AwaitingPayment");
        await AuthorizeAsync(broker, id);
        await WaitForOrderStateAsync(id, "AwaitingInventory");
        await WaitForAsync("Rejected", () => ReservationStatusAsync(id));
        Assert.AreEqual("AwaitingInventory", (await GetOrderAsync(order.Id)).Status);

        await CancelAsync(order.Id);
        await AcknowledgePaymentSettlementAsync(broker, id);
        await WaitForAsync("Cancelled", async () => (await GetOrderAsync(order.Id)).Status);

        Assert.IsNull(await ReadPaymentStateAsync(id), "The payment saga should finalize after settlement.");
        Assert.AreEqual("Released", await ReservationStatusAsync(id));
        Assert.AreEqual(0, await AvailableStockAsync(productId));
    }

    [TestMethod]
    public async Task ConcurrentAuthorizedOrdersForLastUnitAllocateExactlyOnce()
    {
        var broker = RequireLocalBroker();
        var productId = await SeedStockAsync(1);
        var first = await CreateOrderAsync(productId, 1, 24.97m);
        var second = await CreateOrderAsync(productId, 1, 24.97m);
        var firstId = await GetCorrelationIdAsync(first.Id);
        var secondId = await GetCorrelationIdAsync(second.Id);
        await WaitForOrderStateAsync(firstId, "AwaitingPayment");
        await WaitForOrderStateAsync(secondId, "AwaitingPayment");

        await Task.WhenAll(AuthorizeAsync(broker, firstId), AuthorizeAsync(broker, secondId));

        await WaitForAsync("Recorded", async () =>
            await ReservationStatusAsync(firstId) is not null &&
            await ReservationStatusAsync(secondId) is not null ? "Recorded" : null);
        CollectionAssert.AreEquivalent(new[] { "Reserved", "Rejected" },
            new[] { await ReservationStatusAsync(firstId), await ReservationStatusAsync(secondId) });
        Assert.AreEqual(0, await AvailableStockAsync(productId));
    }

    [TestMethod]
    public async Task ShippingCanBeRetriedAfterCaptureAndCompleted()
    {
        var broker = RequireLocalBroker();
        var productId = await SeedStockAsync(1);
        var order = await CreateOrderAsync(productId, 1, 24.97m);
        var id = await GetCorrelationIdAsync(order.Id);
        await WaitForOrderStateAsync(id, "AwaitingPayment");
        await AuthorizeAsync(broker, id);
        await WaitForOrderStateAsync(id, "ReadyForShipping");

        await RequestShippingAsync(order.Id, "approve");
        await WaitForOrderStateAsync(id, "CapturingPayment");
        await WaitForPaymentStateAsync(id, "Capturing");
        await broker.PublishAsync(new PaymentCaptured(id, id));
        await WaitForAsync("Shipping", async () => (await GetOrderAsync(order.Id)).Status);

        await RequestShippingAsync(order.Id, "fail");
        await WaitForAsync("ShippingFailed", async () => (await GetOrderAsync(order.Id)).Status);
        Assert.AreEqual("Reserved", await ReservationStatusAsync(id));
        await RequestShippingAsync(order.Id, "approve");
        await WaitForAsync("Shipping", async () => (await GetOrderAsync(order.Id)).Status);
        Assert.AreEqual("PaymentCapture", await ReadPaymentStateAsync(id));

        await RequestShippingAsync(order.Id, "complete");
        await WaitForAsync("Completed", async () => (await GetOrderAsync(order.Id)).Status);
        Assert.AreEqual("Committed", await ReservationStatusAsync(id));
        Assert.AreEqual(0, await AvailableStockAsync(productId));
        Assert.IsNull(await ReadPaymentStateAsync(id));
        Assert.IsNull(await ReadAsync<string>("Inventory",
            "SELECT CurrentState FROM InventorySagaStates WHERE CorrelationId = @id", id));
    }

    [TestMethod]
    [DataRow("approve")]
    [DataRow("fail")]
    [DataRow("complete")]
    public async Task ShippingActionReturnsNotFoundForUnknownOrder(string action)
    {
        await RequestShippingAsync(-1, action, HttpStatusCode.NotFound);
    }

    private static async Task RequestShippingAsync(int orderId, string action, HttpStatusCode expectedStatus = HttpStatusCode.Accepted)
    {
        using var response = await Api.PutAsync($"{orderId}/shipping/{action}", null);
        Assert.AreEqual(expectedStatus, response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static Task WaitForPaymentStateAsync(Guid id, string state) =>
        WaitForAsync(state, () => ReadPaymentStateAsync(id));

    private static Task<string?> ReadPaymentStateAsync(Guid id) =>
        ReadAsync<string>("SagaOrchestrator", "SELECT CurrentState FROM test.PaymentSagaStates WHERE CorrelationId = @id", id);

    private static IntegrationTestResources RequireLocalBroker()
    {
        var broker = IntegrationTestSetup.LocalResources;
        if (broker is null)
            Assert.Inconclusive("This test publishes fixtures through the local test broker.");
        return broker!;
    }

    private static Task WaitForOrderStateAsync(Guid id, string state)
    {
        return WaitForAsync(state, () => ReadAsync<string>("SagaOrchestrator",
            "SELECT CurrentState FROM test.OrderSagaStates WHERE CorrelationId = @id", id));
    }

    private static Task AuthorizeAsync(IntegrationTestResources broker, Guid id)
    {
        return broker.PublishAsync(
            new PaymentAuthorized(id, $"test-{id:N}", 12.34m, "USD", DateTimeOffset.UtcNow.AddHours(1)));
    }

    private static async Task AcknowledgePaymentSettlementAsync(IntegrationTestResources broker, Guid id)
    {
        // The local Orders suite starts the payment saga. Stub the separate provider service.
        await WaitForPaymentStateAsync(id, "Settling");
        await broker.PublishAsync(new PaymentSettled(id));
    }

    private static async Task<Guid> GetCorrelationIdAsync(int orderId)
    {
        await using var connection = await OpenAsync("OrderFlow");
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT CorrelationId FROM Orders WHERE Id = @id";
        command.Parameters.Add("@id", SqlDbType.Int).Value = orderId;
        return (Guid)(await command.ExecuteScalarAsync()
            ?? throw new AssertFailedException($"Order {orderId} was not found."));
    }

    private static async Task<CreateOrderResponse> CreateOrderAsync(Guid productId, int quantity, decimal amount)
    {
        using var response = await Api.PostAsJsonAsync("", new CreateOrderRequest(productId, quantity, amount));
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync());
        var order = await response.Content.ReadFromJsonAsync<CreateOrderResponse>();
        Assert.IsNotNull(order);
        CreatedOrders.Add(order.Id, productId);
        Assert.AreEqual("AwaitingPayment", order.Status);
        return order;
    }

    private static async Task CancelAsync(int id)
    {
        using var response = await Api.DeleteAsync(id.ToString());
        Assert.AreEqual(HttpStatusCode.Accepted, response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static async Task<GetOrderResponse> GetOrderAsync(int id)
    {
        return await Api.GetFromJsonAsync<GetOrderResponse>(id.ToString())
            ?? throw new AssertFailedException($"Order {id} returned no response body.");
    }

    private static async Task SeedCatalogProductAsync(Guid productId)
    {
        await using var products = await OpenAsync("Products");
        await using var insert = products.CreateCommand();
        insert.CommandText = "INSERT INTO Catalog (ProductId, Item, UnitPrice) VALUES (@id, 'Integration fixture', 1.00)";
        insert.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = productId;
        await insert.ExecuteNonQueryAsync();

        IntegrationTestResources.AddCleanupTask(async () =>
        {
            await using var connection = await OpenAsync("Products");
            await using var delete = connection.CreateCommand();
            delete.CommandText = "DELETE FROM Catalog WHERE ProductId = @id";
            delete.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = productId;
            await delete.ExecuteNonQueryAsync();
        });
    }

    private static async Task<Guid> SeedStockAsync(int quantity)
    {
        var id = Guid.NewGuid();
        await using var connection = await OpenAsync("Inventory");
        await using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO StockItems (ProductId, AvailableQuantity) VALUES (@id, @quantity)";
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        command.Parameters.Add("@quantity", SqlDbType.Int).Value = quantity;
        Assert.AreEqual(1, await command.ExecuteNonQueryAsync());
        StockFixtures.Add(id);
        return id;
    }

    private static Task<string?> ReservationStatusAsync(Guid correlationId)
    {
        return ReadAsync<string>("Inventory",
            "SELECT Status FROM InventoryReservations WHERE CorrelationId = @id", correlationId);
    }

    private static Task<int> AvailableStockAsync(Guid productId) =>
        ReadAsync<int>("Inventory", "SELECT AvailableQuantity FROM StockItems WHERE ProductId = @id", productId);

    protected override  async Task CleanupTestRowsAsync()
    {
        var failures = new List<Exception>();
        var unresolvedProducts = new HashSet<Guid>();
        foreach (var (orderId, productId) in CreatedOrders)
        {
            try
            {
                await CleanupOrderAsync(orderId, productId);
            }
            catch (Exception exception)
            {
                unresolvedProducts.Add(productId);
                failures.Add(new InvalidOperationException($"Could not clean up test order {orderId}.", exception));
            }
        }

        foreach (var productId in StockFixtures.Except(unresolvedProducts))
        {
            try
            {
                await using var inventory = await OpenAsync("Inventory");
                await using var command = inventory.CreateCommand();
                command.CommandText = """
                    DELETE FROM StockItems WHERE ProductId = @productId
                    AND NOT EXISTS (SELECT 1 FROM InventoryReservations WHERE ProductId = @productId)
                    """;
                command.Parameters.Add("@productId", SqlDbType.UniqueIdentifier).Value = productId;
                if (await command.ExecuteNonQueryAsync() != 1)
                    throw new InvalidOperationException("The fixture still has reservations or is missing.");
            }
            catch (Exception exception)
            {
                failures.Add(new InvalidOperationException($"Could not clean up stock fixture {productId}.", exception));
            }
        }

        CreatedOrders.Clear();
        StockFixtures.Clear();
        if (failures.Count > 0)
            throw new AggregateException("Test data cleanup failed.", failures);
    }

    private static async Task CleanupOrderAsync(int orderId, Guid productId)
    {
        await using var orders = await OpenAsync("OrderFlow");
        await using var find = orders.CreateCommand();
        find.CommandText = "SELECT CorrelationId FROM Orders WHERE Id = @orderId AND ProductId = @productId";
        find.Parameters.Add("@orderId", SqlDbType.Int).Value = orderId;
        find.Parameters.Add("@productId", SqlDbType.UniqueIdentifier).Value = productId;
        if (await find.ExecuteScalarAsync() is not Guid correlationId)
            throw new InvalidOperationException("The tracked test order was not found in the configured database.");

        var status = (await GetOrderAsync(orderId)).Status;
        if (status is "Processing" or "AwaitingInventory" or "AwaitingPayment" or "Shipping" or "ShippingFailed")
        {
            await CancelAsync(orderId);
            if (status != "AwaitingPayment" && IntegrationTestSetup.LocalResources is { } broker)
                await AcknowledgePaymentSettlementAsync(broker, correlationId);
        }

        await WaitForAsync("Settled", async () =>
        {
            var current = (await GetOrderAsync(orderId)).Status;
            return current is "Failed" or "Cancelled" or "Completed" ? "Settled" : current;
        });

        await using var inventory = await OpenAsync("Inventory");
        await using var delete = inventory.CreateCommand();
        delete.CommandText = """
            DELETE FROM InventoryReservations
            WHERE CorrelationId = @id AND Status IN ('Rejected', 'Released', 'Committed')
            """;
        delete.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = correlationId;
        await delete.ExecuteNonQueryAsync();
        Assert.IsNull(await ReservationStatusAsync(correlationId), "Cleanup cannot remove a reservation that still holds stock.");

        await using var saga = await OpenAsync("SagaOrchestrator");
        await using var deleteSaga = saga.CreateCommand();
        deleteSaga.CommandText = """
            DELETE FROM test.PaymentSagaStates WHERE CorrelationId = @id;
            DELETE FROM test.OrderSagaStates WHERE CorrelationId = @id;
            """;
        deleteSaga.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = correlationId;
        await deleteSaga.ExecuteNonQueryAsync();

        await using var transaction = orders.BeginTransaction();
        await using var deleteOrder = orders.CreateCommand();
        deleteOrder.Transaction = transaction;
        deleteOrder.CommandText = """
            DELETE FROM Orders WHERE Id = @orderId AND ProductId = @productId AND CorrelationId = @id;
            """;
        deleteOrder.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = correlationId;
        deleteOrder.Parameters.Add("@orderId", SqlDbType.Int).Value = orderId;
        deleteOrder.Parameters.Add("@productId", SqlDbType.UniqueIdentifier).Value = productId;
        await deleteOrder.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
    }
}
