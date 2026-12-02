using OrderFlow.SharedInfrastructure.ExceptionHandling;

namespace OrderFlow.Payments.Domain;

public class Payment
{
    public Guid PaymentId { get; private set; }
    public string PaymentDesc { get; private set; } = null!;
    public decimal PaymentAmt { get; private set; }
    public string Status { get; private set; } = null!;

    public OrderPayment? OrderPayment { get; private set; }

    private Payment() { }

    public Payment(Guid paymentId, string paymentDesc, decimal paymentAmt, string status, Guid? orderId = null, Guid? correlationId = null)
    {
        if (paymentId == Guid.Empty)
            throw new DomainValidationException("A payment ID is required.");

        Update(paymentDesc, paymentAmt, status);
        PaymentId = paymentId;

        if (orderId.HasValue != correlationId.HasValue)
            throw new DomainValidationException("Order ID and correlation ID must be supplied together.");

        if (orderId is Guid linkedOrderId && correlationId is Guid linkedCorrelationId)
            OrderPayment = new OrderPayment(paymentId, linkedOrderId, linkedCorrelationId);
    }

    public void Update(string paymentDesc, decimal paymentAmt, string status)
    {
        if (string.IsNullOrWhiteSpace(paymentDesc) || paymentDesc.Length > 50)
            throw new DomainValidationException("Payment description must contain 1 to 50 characters.");

        if (paymentAmt <= 0 || paymentAmt > 9_999_999_999_999_999.99m ||
            decimal.Round(paymentAmt, 2) != paymentAmt)
        {
            throw new DomainValidationException(
                "Payment amount must be positive and fit decimal(18,2).");
        }

        if (string.IsNullOrWhiteSpace(status) || status.Length > 20 ||
            status.Any(character => !char.IsAsciiLetterOrDigit(character)))
        {
            throw new DomainValidationException(
                "Payment status must contain 1 to 20 ASCII letters or digits.");
        }

        PaymentDesc = paymentDesc;
        PaymentAmt = paymentAmt;
        Status = status;
    }
}
