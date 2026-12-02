namespace OrderFlow.Payments.Domain;

public sealed class OrderPayment
{
    public Guid PaymentId { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid CorrelationId { get; private set; }
    public Payment Payment { get; private set; } = null!;

    private OrderPayment() { }

    public OrderPayment(Guid paymentId, Guid orderId, Guid correlationId)
    {
        PaymentId = paymentId;
        OrderId = orderId;
        CorrelationId = correlationId;
    }
}
