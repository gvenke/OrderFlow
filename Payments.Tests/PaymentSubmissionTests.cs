using System.Data;
using System.Net;
using System.Net.Http.Json;
using OrderFlow.SharedContracts.Requests;
using OrderFlow.SharedContracts.Responses;

[assembly: DoNotParallelize]

namespace Payments.Tests;

[TestClass]
[TestCategory("Integration")]
public class PaymentSubmissionTests
{
    private static readonly Uri Endpoint = new("api/v1/payments", UriKind.Relative);
    private readonly Guid _paymentId = Guid.NewGuid();

    [TestMethod]
    public async Task SubmissionPersistsPaymentAndIdenticalRetryReturnsSameRecord()
    {
        var request = NewPayment();
        var expected = new RecordPaymentResponse(
            request.PaymentId, request.PaymentDesc, request.PaymentAmt, request.Status);

        Assert.AreEqual(expected, await SubmitAsync(request));
        Assert.AreEqual(expected, await SubmitAsync(request));
        Assert.AreEqual(expected, await ReadSavedPaymentAsync());
        Assert.IsNull(await ReadOrderLinkAsync());
    }

    [TestMethod]
    public async Task ReusingPaymentIdWithDifferentValuesReturnsConflict()
    {
        var request = NewPayment();
        var saved = await SubmitAsync(request);

        using var response = await PaymentsTestHost.Api.PostAsJsonAsync(
            Endpoint, request with { PaymentAmt = request.PaymentAmt + 1 });

        Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
        Assert.AreEqual(saved, await ReadSavedPaymentAsync());
    }

    [TestMethod]
    public async Task InvalidAmountReturnsBadRequestAndDoesNotCreatePayment()
    {
        using var response = await PaymentsTestHost.Api.PostAsJsonAsync(
            Endpoint, NewPayment() with { PaymentAmt = 0 });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.IsNull(await ReadSavedPaymentAsync());

        using var lookup = await PaymentsTestHost.Api.GetAsync($"api/v1/payments/{_paymentId}");
        Assert.AreEqual(HttpStatusCode.NotFound, lookup.StatusCode);
    }

    [TestMethod]
    public async Task GetByIdReturnsNotFoundForMissingPayment()
    {
        using var response = await PaymentsTestHost.Api.GetAsync($"api/v1/payments/{_paymentId}");

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task UpdateReturnsNoContentAndGetReturnsUpdatedPayment()
    {
        var saved = await SubmitAsync(NewPayment());
        var url = $"api/v1/payments/{saved.PaymentId}";
        var request = new UpdatePaymentRequest("Updated payment description", 24.75m, "Settled");

        using var update = await PaymentsTestHost.Api.PutAsJsonAsync(url, request);
        Assert.AreEqual(HttpStatusCode.NoContent, update.StatusCode);

        using var lookup = await PaymentsTestHost.Api.GetAsync(url);
        Assert.AreEqual(HttpStatusCode.OK, lookup.StatusCode);
        var expected = new RecordPaymentResponse(
            saved.PaymentId, request.PaymentDesc, request.PaymentAmt, request.Status);
        Assert.AreEqual(expected, await lookup.Content.ReadFromJsonAsync<RecordPaymentResponse>());
    }

    [TestMethod]
    public async Task UpdateReturnsNotFoundForMissingPayment()
    {
        var payment = NewPayment();
        var request = new UpdatePaymentRequest(payment.PaymentDesc, payment.PaymentAmt, payment.Status);

        using var response = await PaymentsTestHost.Api.PutAsJsonAsync($"api/v1/payments/{_paymentId}", request);

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task SubmissionWithBothIdsPersistsOneOrderLink()
    {
        var orderId = Guid.NewGuid();
        var correlationId = Guid.NewGuid();
        var request = NewPayment() with { OrderID = orderId, CorrelationId = correlationId };
        var payment = await SubmitAsync(request);

        Assert.AreEqual(payment, await SubmitAsync(request));
        Assert.AreEqual<(Guid, Guid)?>((orderId, correlationId), await ReadOrderLinkAsync());

        using var conflict = await PaymentsTestHost.Api.PostAsJsonAsync(
            Endpoint, request with { CorrelationId = Guid.NewGuid() });
        Assert.AreEqual(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.AreEqual<(Guid, Guid)?>((orderId, correlationId), await ReadOrderLinkAsync());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task SubmissionWithOnlyOneOrderIdentifierReturnsBadRequest(bool includeOrderId)
    {
        var request = includeOrderId
            ? NewPayment() with { OrderID = Guid.NewGuid() }
            : NewPayment() with { CorrelationId = Guid.NewGuid() };

        using var response = await PaymentsTestHost.Api.PostAsJsonAsync(Endpoint, request);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.IsNull(await ReadSavedPaymentAsync());
        Assert.IsNull(await ReadOrderLinkAsync());
    }

    [TestCleanup]
    public async Task RemovePaymentFixture()
    {
        await using var connection = await PaymentsTestHost.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM dbo.OrderPayments WHERE PaymentID = @paymentId;
            DELETE FROM dbo.Payments WHERE PaymentId = @paymentId;
            """;
        command.Parameters.Add("@paymentId", SqlDbType.UniqueIdentifier).Value = _paymentId;
        await command.ExecuteNonQueryAsync();
    }

    private RecordPaymentRequest NewPayment() =>
        new(_paymentId, "Payments integration test", 12.34m, "Captured");

    private static async Task<RecordPaymentResponse> SubmitAsync(RecordPaymentRequest request)
    {
        using var response = await PaymentsTestHost.Api.PostAsJsonAsync(Endpoint, request);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        var payment = await response.Content.ReadFromJsonAsync<RecordPaymentResponse>()
            ?? throw new AssertFailedException("Payment response body was empty.");
        var location = response.Headers.Location
            ?? throw new AssertFailedException("Payment response did not include a Location header.");
        var lookupUrl = new Uri(PaymentsTestHost.Api.BaseAddress!, location);
        Assert.AreEqual($"/api/v1/payments/{request.PaymentId}", lookupUrl.AbsolutePath);

        using var lookup = await PaymentsTestHost.Api.GetAsync(lookupUrl);
        Assert.AreEqual(HttpStatusCode.OK, lookup.StatusCode);
        Assert.AreEqual(payment, await lookup.Content.ReadFromJsonAsync<RecordPaymentResponse>());
        return payment;
    }


    private async Task<(Guid OrderId, Guid CorrelationId)?> ReadOrderLinkAsync()
    {
        await using var connection = await PaymentsTestHost.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT OrderID, CorrelationID FROM dbo.OrderPayments WHERE PaymentID = @paymentId";
        command.Parameters.Add("@paymentId", SqlDbType.UniqueIdentifier).Value = _paymentId;
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? (reader.GetGuid(0), reader.GetGuid(1)) : null;
    }

    private async Task<RecordPaymentResponse?> ReadSavedPaymentAsync()
    {
        await using var connection = await PaymentsTestHost.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT PaymentId, PaymentDesc, PaymentAmt, Status
            FROM dbo.Payments
            WHERE PaymentId = @paymentId
            """;
        command.Parameters.Add("@paymentId", SqlDbType.UniqueIdentifier).Value = _paymentId;
        await using var reader = await command.ExecuteReaderAsync();

        return await reader.ReadAsync()
            ? new RecordPaymentResponse(
                reader.GetGuid(0), reader.GetString(1), reader.GetDecimal(2), reader.GetString(3))
            : null;
    }
}