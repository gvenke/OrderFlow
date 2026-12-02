namespace OrderFlow.Payments.Domain;

public class OrderPayment(Guid paymentId, Guid orderId, Guid correlationId)
{
    public Guid PaymentId { get; private set; } = paymentId;
    public Guid OrderId { get; private set; } = orderId;
    public Guid CorrelationId { get; private set; } = correlationId;
    public Payment Payment { get; private set; } = null!;

    private OrderPayment() : this(default, default, default) { }
}
