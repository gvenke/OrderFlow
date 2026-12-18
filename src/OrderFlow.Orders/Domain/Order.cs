using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using OrderFlow.SharedInfrastructure.ExceptionHandling;

namespace OrderFlow.Domain.Orders;

public class Order
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; private set; }

    public Guid CorrelationId { get; private set; } = Guid.NewGuid();
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }

    // enforces optimistic ocncurrency
    public byte[] RowVersion { get; private set; } = [];

    public OrderStatus Status { get; set; }

    public decimal Amount { get; set; }

    public DateTime CreatedAtUtc { get; private set; }

    // Required by EF Core
    private Order() { }

    public static Order Create(Guid productId, int quantity, decimal amount)
    {
        if (productId == Guid.Empty)
            throw new DomainValidationException(
                "Product ID is required.");

        if (quantity <= 0)
            throw new DomainValidationException(
                "Quantity must be positive.");

        if (amount <= 0)
            throw new DomainValidationException(
                "Amount must be positive.");

        return new Order
        {
            ProductId = productId,
            Quantity = quantity,
            Status = OrderStatus.AwaitingPayment,
            CreatedAtUtc = DateTime.UtcNow,
            Amount = amount
        };
    }

    public void UpdateQuantity(int quantity)
    {
        if (quantity <= 0)
            throw new DomainValidationException(
                "Quantity must be positive.");

        Quantity = quantity;
    }

    public void StartAwaitingInventory()
    {
        if (Status == OrderStatus.AwaitingPayment)
            Status = OrderStatus.AwaitingInventory;
    }

    public void StartProcessing()
    {
        // A late or duplicate message must not overwrite a newer status.
        if (Status == OrderStatus.AwaitingInventory)
            Status = OrderStatus.Processing;
    }

    public void StartShipping()
    {
        if (Status is OrderStatus.Processing or OrderStatus.ShippingFailed)
            Status = OrderStatus.Shipping;
    }

    public void FailShipping()
    {
        if (Status == OrderStatus.Shipping)
            Status = OrderStatus.ShippingFailed;
    }

    public void Complete()
    {
        if (Status == OrderStatus.Completed)
            return;

        if (Status is not (OrderStatus.Processing or OrderStatus.AwaitingInventory or OrderStatus.AwaitingPayment or OrderStatus.Shipping or OrderStatus.ShippingFailed))
            throw new BusinessRuleException(
                "Only processing orders can be completed.");

        Status = OrderStatus.Completed;
    }

    public void Fail()
    {
        
        if (Status == OrderStatus.Failed)
            return;

        if (Status is OrderStatus.Completed or OrderStatus.Cancelled)
        throw new BusinessRuleException(
            "Cannot fail a finalized order.");

        Status = OrderStatus.Failed;
    }

    public void MarkCancelled()
    {
        if (Status == OrderStatus.Cancelled)
            return;

        if (Status is OrderStatus.Completed or OrderStatus.Failed)
        {
            throw new BusinessRuleException(
                "A finalized order cannot be cancelled.");
        }

        Status = OrderStatus.Cancelled;
    }
}


public enum OrderStatus
{
    Processing,
    Completed,
    Failed,
    Cancelled,
    AwaitingPayment,
    Shipping,
    ShippingFailed,
    AwaitingInventory
}