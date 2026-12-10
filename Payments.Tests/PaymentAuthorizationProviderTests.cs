using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Payments.Tests;

[TestClass]
[TestCategory("Integration")]
public class PaymentAuthorizationProviderTests
{
    [TestMethod]
    [DataRow("mock", "The order correlation ID is required.")]
    [DataRow("MOCK", "The order correlation ID is required.")]
    [DataRow("unknown", "The payment authorization provider is unsupported.")]
    public async Task AuthorizeSelectsProviderFromRoute(string provider, string expectedDetail)
    {
        using var response = await PaymentsTestHost.Api.PostAsJsonAsync(
            $"api/v1/payments/authorize/{provider}", new { correlationId = Guid.Empty });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.AreEqual(expectedDetail, problem.GetProperty("detail").GetString());
    }
}
