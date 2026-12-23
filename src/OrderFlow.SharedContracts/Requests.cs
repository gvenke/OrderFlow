using System.ComponentModel.DataAnnotations;

namespace OrderFlow.SharedContracts.Requests;

public record CreateOrderRequest(
   [Required] Guid ProductId,
    [Required, MinLength(1)] int Quantity,
    [Required, MinLength(1)] decimal Amount);

public record UpdateOrderRequest(
    [Required, MinLength(1)] int Quantity);

public record RecordPaymentRequest(
    [Required] Guid PaymentId, string PaymentDesc, [Required, MinLength(1)] decimal PaymentAmt, string Status, Guid? OrderID = null, Guid? CorrelationId = null);

public record UpdatePaymentRequest(string PaymentDesc, [Required, MinLength(1)] decimal PaymentAmt, [Required] string Status);

public record UpdateInventoryRequest([Required] Guid ProductId, [Required, MinLength(1)] int Quantity);

public record LoginRequest([Required, StringLength(20)] string UserName, [Required] string Password);

