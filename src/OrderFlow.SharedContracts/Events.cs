namespace OrderFlow.SharedContracts.Events;

public interface IEvent
{
    Guid CorrelationId { get; }
}

public interface IPayment;

public record OrderReservationRequested(
    Guid CorrelationId,
    Guid ProductId,
    int Quantity) : IEvent;

public record OrderCheckoutSubmitted(Guid CorrelationId) : IEvent;

public record OrderSubmitted(
    Guid CorrelationId,
    Guid ProductId,
    int Quantity) : IEvent;

public record OrderCancellationRequested(
    Guid CorrelationId) : IEvent;

public record OrderCancelled(
    Guid CorrelationId) : IEvent;

public record OrderProcessingStarted(
    Guid CorrelationId) : IEvent;


public record OrderCompleted(
    Guid CorrelationId) : IEvent;

public record OrderFailed(
    Guid CorrelationId,
    string Reason) : IEvent;

public record ReserveInventory(
    Guid CorrelationId,
    Guid ProductId,
    int Quantity) : IEvent;

public record InventoryReserved(Guid CorrelationId) : IEvent;
public record OrderReadyForPayment(Guid CorrelationId) : IEvent;
public record OrderStatusChanged(Guid CorrelationId, int OrderId, string Status) : IEvent;

public record InventoryRejected(
    Guid CorrelationId,
    string Reason) : IEvent;

public record ReleaseInventory(Guid CorrelationId) : IEvent;

public record InventoryReleased(Guid CorrelationId) : IEvent;

public record AuthorizePayment(Guid CorrelationId) : IEvent;

public record CapturePayment(Guid CorrelationId, Guid PaymentId, string PaymentDesc, decimal PaymentAmt) : IEvent;

public record PaymentAuthorized(Guid CorrelationId, string ProviderPaymentId, decimal AuthorizedAmount, string Currency, DateTimeOffset CaptureBefore) : IEvent;

public record PaymentAuthorizationFailed(Guid CorrelationId, string Reason) : IEvent;

public record PaymentCaptured(Guid CorrelationId, Guid PaymentId) : IEvent;

public record PaymentCaptureFailed(Guid CorrelationId, Guid PaymentId, string Reason) : IEvent;
public record OrderCreated(Guid CorrelationId, Guid ProductId, int Quantity, decimal Amount) : IEvent;
public record ShippingApprovalRequested(Guid CorrelationId) : IEvent;
public record ShippingSucceeded(Guid CorrelationId) : IEvent;
public record ShippingFailed(Guid CorrelationId) : IEvent;
public record OrderShippingStarted(Guid CorrelationId) : IEvent;
public record PaymentWorkflowStarted(PaymentAuthorized Authorization) : IEvent
{
    public Guid CorrelationId => Authorization.CorrelationId;
}
public record PaymentWorkflowReady(Guid CorrelationId) : IEvent;
public record CaptureAuthorizedPayment(Guid CorrelationId, string ProviderPaymentId, decimal Amount, DateTimeOffset CaptureBefore) : IEvent;
public record PaymentCaptureRequested(Guid CorrelationId) : IEvent;
public record ClosePaymentWorkflow(Guid CorrelationId, bool Cancel) : IEvent;
public record SettleCancelledPayment(Guid CorrelationId, string ProviderPaymentId) : IEvent;
public record PaymentSettled(Guid CorrelationId) : IEvent;
public record PaymentWorkflowClosed(Guid CorrelationId) : IEvent;
public record InventoryStockUpdated(Guid ProductId);
public record RetryInventoryAllocation(Guid CorrelationId) : IEvent;
public record CloseInventoryWorkflow(Guid CorrelationId, bool Release) : IEvent;
public record InventoryWorkflowClosed(Guid CorrelationId) : IEvent;
public record OrderShippingFailed(Guid CorrelationId) : IEvent;
public record StartInventoryWorkflow(Guid CorrelationId, Guid ProductId, int Quantity) : IEvent;
public record InventoryAllocationSucceeded(Guid CorrelationId) : IEvent;
public record OrderPaymentCaptured(Guid CorrelationId) : IEvent;
public record OrderPaymentCaptureFailed(Guid CorrelationId, string Reason) : IEvent;
public record InventoryAllocationStarted(Guid CorrelationId) : IEvent;
public record OrderAwaitingInventoryRecorded(Guid CorrelationId) : IEvent;
public record OrderProcessingRecorded(Guid CorrelationId) : IEvent;
public record CommitInventory(Guid CorrelationId) : IEvent;
public record InventoryCommitted(Guid CorrelationId) : IEvent;
public record OrderQuantityUpdateRequested(Guid CorrelationId, int Quantity) : IEvent;
