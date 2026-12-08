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
    // Keep fixtures across test instances so assembly cleanup can settle orders before stopping the services.
    private static readonly Dictionary<int, Guid> CreatedOrders = new();
    private static readonly HashSet<Guid> StockFixtures = new();
    private static readonly HttpClient Api = new()
    {
        BaseAddress = new Uri(IntegrationTestSetup.ApiAddress, "/api/v1/orders/"),
        Timeout = TimeSpan.FromSeconds(15)
    };

    [TestMethod]
    public async Task CreatedOrderCanBeListedAndCancelled()
    {
        var productId = await SeedStockAsync(1);
        var order = await CreateOrderAsync(productId, 1);
        var saved = await GetOrderAsync(order.Id);
        Assert.AreEqual(productId, saved.ProductId);
        Assert.AreEqual(1, saved.Quantity);
        var orders = await Api.GetFromJsonAsync<GetOrderResponse[]>("");
        Assert.IsNotNull(orders);
        Assert.IsNotNull(Array.Find(orders, item => item.Id == order.Id));
        await CancelAsync(order.Id);
        await WaitForAsync("Cancelled", async () => (await GetOrderAsync(order.Id)).Status);
        using var submit = await Api.PutAsync($"{order.Id}/submit", null);
        Assert.AreEqual(HttpStatusCode.Conflict, submit.StatusCode);
    }

    [TestMethod]
    public async Task InvalidCreateReturnsBadRequest()
    {
        using var response = await Api.PostAsJsonAsync("", new CreateOrderRequest(Guid.Empty, 0));
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    public async Task MissingProductFailsAndCannotBeSubmitted()
    {
        var order = await CreateOrderAsync(Guid.NewGuid(), 1);
        var correlationId = await GetCorrelationIdAsync(order.Id);
        await WaitForAsync("Failed", async () => (await GetOrderAsync(order.Id)).Status);
        await AssertRejectionAsync(correlationId, "The product is missing from Inventory.");
        using var repeat = await Api.PutAsync($"{order.Id}/submit", null);
        Assert.AreEqual(HttpStatusCode.Conflict, repeat.StatusCode);
    }

    [TestMethod]
    public async Task InsufficientStockFailsWithoutReducingAvailableStock()
    {
        var productId = await SeedStockAsync(1);
        var order = await CreateOrderAsync(productId, 2);
        var correlationId = await GetCorrelationIdAsync(order.Id);
        await WaitForAsync("Failed", async () => (await GetOrderAsync(order.Id)).Status);
        await AssertRejectionAsync(correlationId, "Insufficient available stock.");
        Assert.AreEqual(1, await AvailableStockAsync(productId));
    }

    [TestMethod]
    public async Task ConcurrentOrdersForLastUnitProduceExactlyOneReservation()
    {
        var productId = await SeedStockAsync(1);
        var first = await CreateOrderAsync(productId, 1);
        var second = await CreateOrderAsync(productId, 1);

        var orders = new[] { first, second };
        var correlations = await Task.WhenAll(GetCorrelationIdAsync(first.Id), GetCorrelationIdAsync(second.Id));
        string?[] outcomes = [];
        await WaitForAsync("Recorded", async () =>
        {
            outcomes = await Task.WhenAll(
                ReservationStatusAsync(correlations[0]),
                ReservationStatusAsync(correlations[1]));
            return outcomes.All(status => status is not null)
                ? "Recorded"
                : string.Join(", ", outcomes.Select(status => status ?? "<missing>"));
        });

        CollectionAssert.AreEquivalent(new[] { "Reserved", "Rejected" }, outcomes);
        var winnerIndex = Array.IndexOf(outcomes, "Reserved");
        var winner = orders[winnerIndex];
        var loser = orders[1 - winnerIndex];

        await WaitForAsync("AwaitingPayment", async () => (await GetOrderAsync(winner.Id)).Status);
        await WaitForAsync("Failed", async () => (await GetOrderAsync(loser.Id)).Status);
        await AssertRejectionAsync(correlations[1 - winnerIndex], "Insufficient available stock.");
        Assert.AreEqual(0, await AvailableStockAsync(productId));
    }

    [TestMethod]
    public async Task ReservationReducesStockAndCancellationReturnsItOnce()
    {
        var productId = await SeedStockAsync(3);
        var order = await CreateOrderAsync(productId, 2);
        var id = await GetCorrelationIdAsync(order.Id);
        await WaitForAsync("AwaitingPayment", () => ReadAsync<string>(
            "SagaOrchestrator", "SELECT CurrentState FROM test.OrderSagaStates WHERE CorrelationId = @id", id));
        await WaitForAsync("AwaitingPayment", async () => (await GetOrderAsync(order.Id)).Status);
        Assert.AreEqual("Reserved", await ReservationStatusAsync(id));
        Assert.AreEqual(1, await AvailableStockAsync(productId));

        using var update = await Api.PutAsJsonAsync(order.Id.ToString(), new UpdateOrderRequest(1));
        Assert.AreEqual(HttpStatusCode.Conflict, update.StatusCode);
        await CancelAsync(order.Id);
        await WaitForAsync("Cancelled", async () => (await GetOrderAsync(order.Id)).Status);
        Assert.AreEqual("Released", await ReservationStatusAsync(id));
        Assert.AreEqual(3, await AvailableStockAsync(productId));

        await CancelAsync(order.Id);
        Assert.AreEqual("Cancelled", (await GetOrderAsync(order.Id)).Status);
        Assert.AreEqual(3, await AvailableStockAsync(productId));
    }

    [TestMethod]
    public async Task MissingReservationReplyRetriesWithoutDeductingStockAgain()
    {
        var productId = await SeedStockAsync(3);
        var order = await CreateOrderAsync(productId, 2);
        var id = await GetCorrelationIdAsync(order.Id);
        Task<string?> ReadSagaState()
        {
            return ReadAsync<string>(
                "SagaOrchestrator", "SELECT CurrentState FROM test.OrderSagaStates WHERE CorrelationId = @id", id);
        }

        await WaitForAsync("AwaitingPayment", ReadSagaState);
        await WaitForAsync("AwaitingPayment", async () => (await GetOrderAsync(order.Id)).Status);
        Assert.AreEqual(1, await AvailableStockAsync(productId));

        // Re-create the durable state left when Inventory committed but its reply never arrived.
        // The real worker, RabbitMQ, saga, and Inventory consumer handle the retry.
        await using (var connection = await OpenAsync("SagaOrchestrator"))
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE test.OrderSagaStates
                SET CurrentState = 'AwaitingInventory',
                    InventoryAttempts = 1,
                    InventoryDeadlineUtc = SYSUTCDATETIME()
                WHERE CorrelationId = @id AND CurrentState = 'AwaitingPayment'
                """;
            command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            Assert.AreEqual(1, await command.ExecuteNonQueryAsync());
        }

        await WaitForAsync("AwaitingPayment", ReadSagaState);
        Assert.AreEqual(2, await ReadAsync<int>("SagaOrchestrator",
            "SELECT InventoryAttempts FROM test.OrderSagaStates WHERE CorrelationId = @id", id));
        Assert.AreEqual("Reserved", await ReservationStatusAsync(id));
        Assert.AreEqual(1, await AvailableStockAsync(productId));

        await CancelAsync(order.Id);
        await WaitForAsync("Cancelled", async () => (await GetOrderAsync(order.Id)).Status);
        Assert.AreEqual(3, await AvailableStockAsync(productId));
    }

    [TestMethod]
    public async Task CheckoutSubmissionWaitsForAuthorizationAndCanBeRetried()
    {
        var productId = await SeedStockAsync(1);
        var order = await CreateOrderAsync(productId, 1);
        var correlationId = await GetCorrelationIdAsync(order.Id);
        await WaitForAsync("AwaitingPayment", async () => (await GetOrderAsync(order.Id)).Status);

        var submitted = await SubmitAsync(order.Id);
        // Retry while the saga is still waiting for payment authorization.
        var repeated = await SubmitAsync(order.Id);

        Assert.AreEqual(correlationId, submitted.CorrelationId);
        Assert.AreEqual(submitted, repeated);
        await WaitForAsync("AwaitingPaymentAuthorization", () => ReadAsync<string>(
            "SagaOrchestrator", "SELECT CurrentState FROM test.OrderSagaStates WHERE CorrelationId = @id", correlationId));
        await WaitForAsync("AwaitingAuthorization", () => ReadAsync<string>(
            "SagaOrchestrator", "SELECT CurrentState FROM test.PaymentSagaStates WHERE CorrelationId = @id", correlationId));
        Assert.AreEqual("Submitted", (await GetOrderAsync(order.Id)).Status);
        Assert.AreEqual("Reserved", await ReservationStatusAsync(correlationId));
        Assert.AreEqual(0, await AvailableStockAsync(productId));

        await CancelAsync(order.Id);
        await WaitForAsync("Cancelled", async () => (await GetOrderAsync(order.Id)).Status);
        Assert.AreEqual("Released", await ReservationStatusAsync(correlationId));
        Assert.AreEqual(1, await AvailableStockAsync(productId));
    }

    [TestMethod]
    public async Task AuthorizationBeforeSubmissionMakesOrderReadyWithoutSendingAuthorizationRequest()
    {
        var resources = IntegrationTestSetup.LocalResources;
        if (resources is null)
        {
            Assert.Inconclusive("This test requires the local RabbitMQ test host for message observation.");
            return;
        }

        var productId = await SeedStockAsync(1);
        var order = await CreateOrderAsync(productId, 1);
        var id = await GetCorrelationIdAsync(order.Id);
        await WaitForAsync("AwaitingPayment", async () => (await GetOrderAsync(order.Id)).Status);

        var queue = $"test-payment-observation-{id:N}";
        try
        {
            await resources.ObservePaymentSagaAsync(queue);
            await resources.PublishPaymentAuthorizedAsync(
                new PaymentAuthorized(id, $"test-{id:N}", 12.34m, "USD", DateTimeOffset.UtcNow.AddHours(1)));
            await WaitForAsync("AwaitingCheckoutSubmission", () => ReadAsync<string>(
                "SagaOrchestrator", "SELECT CurrentState FROM test.OrderSagaStates WHERE CorrelationId = @id", id));
            await WaitForAsync("Authorized", () => ReadAsync<string>(
                "SagaOrchestrator", "SELECT CurrentState FROM test.PaymentSagaStates WHERE CorrelationId = @id", id));

            Assert.AreEqual(Guid.Empty, await ReadAsync<Guid>(
                "SagaOrchestrator", "SELECT PaymentId FROM test.PaymentSagaStates WHERE CorrelationId = @id", id));
            Assert.AreEqual($"test-{id:N}", await ReadAsync<string>(
                "SagaOrchestrator", "SELECT ProviderPaymentId FROM test.PaymentSagaStates WHERE CorrelationId = @id", id));

            await SubmitAsync(order.Id);
            await WaitForAsync("ReadyForShipping", () => ReadAsync<string>(
                "SagaOrchestrator", "SELECT CurrentState FROM test.OrderSagaStates WHERE CorrelationId = @id", id));

            // Allow the consumer outbox to dispatch any command staged by the transition.
            var observation = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                Assert.IsFalse(await resources.ReadAuthorizationRequestAsync(queue, id),
                    "Submission sent AuthorizePayment after authorization was already recorded.");
                await Task.Delay(TimeSpan.FromMilliseconds(200));
            } while (observation.Elapsed < TimeSpan.FromSeconds(3));

            Assert.AreEqual("Authorized", await ReadAsync<string>(
                "SagaOrchestrator", "SELECT CurrentState FROM test.PaymentSagaStates WHERE CorrelationId = @id", id));
        }
        finally
        {
            await resources.DeleteObservationQueueAsync(queue);
        }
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

    private static async Task<CreateOrderResponse> CreateOrderAsync(Guid productId, int quantity)
    {
        using var response = await Api.PostAsJsonAsync("", new CreateOrderRequest(productId, quantity));
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync());
        var order = await response.Content.ReadFromJsonAsync<CreateOrderResponse>();
        Assert.IsNotNull(order);
        CreatedOrders.Add(order.Id, productId);
        Assert.AreEqual("Pending", order.Status);
        return order;
    }

    private static async Task<SubmitOrderResponse> SubmitAsync(int id)
    {
        using var response = await Api.PutAsync($"{id}/submit", null);
        Assert.AreEqual(HttpStatusCode.Accepted, response.StatusCode, await response.Content.ReadAsStringAsync());
        var submitted = await response.Content.ReadFromJsonAsync<SubmitOrderResponse>();
        Assert.IsNotNull(submitted);
        Assert.AreEqual(id, submitted.Id);
        Assert.AreEqual("Submitted", submitted.Status);
        Assert.AreNotEqual(Guid.Empty, submitted.CorrelationId);
        return submitted;
    }

    private static async Task CancelAsync(int id)
    {
        using var response = await Api.DeleteAsync(id.ToString());
        Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static async Task<GetOrderResponse> GetOrderAsync(int id)
    {
        return await Api.GetFromJsonAsync<GetOrderResponse>(id.ToString())
            ?? throw new AssertFailedException($"Order {id} returned no response body.");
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

    private static async Task AssertRejectionAsync(Guid correlationId, string reason)
    {
        Assert.AreEqual("Rejected", await ReservationStatusAsync(correlationId));
        Assert.AreEqual(reason, await ReadAsync<string>("Inventory",
            "SELECT RejectionReason FROM InventoryReservations WHERE CorrelationId = @id", correlationId));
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
        if (status is "Pending" or "Processing" or "AwaitingPayment" or "Submitted")
        {
            using var cancellation = await Api.DeleteAsync(orderId.ToString());
            if (cancellation.StatusCode != HttpStatusCode.Conflict)
                Assert.AreEqual(HttpStatusCode.NoContent, cancellation.StatusCode, await cancellation.Content.ReadAsStringAsync());
        }

        await WaitForAsync("Settled", async () =>
        {
            var current = (await GetOrderAsync(orderId)).Status;
            return current is "Draft" or "Failed" or "Cancelled" or "Completed" ? "Settled" : current;
        });

        await using var inventory = await OpenAsync("Inventory");
        await using var delete = inventory.CreateCommand();
        delete.CommandText = """
            DELETE FROM InventoryReservations
            WHERE CorrelationId = @id AND Status IN ('Rejected', 'Released')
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