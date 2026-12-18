using System.Linq.Expressions;
using MassTransit;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using OrderFlow.SharedContracts.Constants;
using OrderFlow.SharedContracts.Events;
using SagaOrchestrator.Persistence;

namespace SagaOrchestrator.Sagas;

public class OrderState : SagaStateMachineInstance
{
    public Guid CorrelationId { get; set; }

    public string CurrentState { get; set; } = string.Empty;

    public Guid ProductId { get; set; }

    public int Quantity { get; set; }

    public DateTime SubmittedAtUtc { get; set; }

    public DateTime? InventoryDeadlineUtc { get; set; }

    public int InventoryAttempts { get; set; }

    public string? InventoryRecoveryReason { get; set; }


}

public class OrderStateMap : SagaClassMap<OrderState>
{
    protected override void Configure(EntityTypeBuilder<OrderState> entity, ModelBuilder model)
    {
        entity.ToTable("OrderSagaStates");

        entity.Property(x => x.CurrentState)
            .HasMaxLength(64);

        entity.Property(x => x.ProductId)
            .IsRequired();

        entity.Property(x => x.Quantity)
            .IsRequired();

        entity.Property(x => x.SubmittedAtUtc)
            .IsRequired();

        entity.HasIndex(x => x.InventoryDeadlineUtc)
            .HasFilter("[InventoryDeadlineUtc] IS NOT NULL");
        entity.Property(x => x.InventoryRecoveryReason).HasMaxLength(200);
    }
}

public class OrderStateDefinition
    : SagaDefinition<OrderState>
{
    public OrderStateDefinition()
    {
        Endpoint(e =>
        {
            e.Name = "order-saga";
            e.ConcurrentMessageLimit = 8;
        });
    }

    protected override void ConfigureSaga(IReceiveEndpointConfigurator endpointConfigurator, ISagaConfigurator<OrderState> sagaConfigurator, IRegistrationContext context)
    {
        endpointConfigurator.UseMessageRetry(r =>
            r.Intervals(
                100,
                500,
                1000,
                2000,
                5000,
                10000));

        endpointConfigurator
            .UseEntityFrameworkOutbox<SagaOrchestratorDbContext>(
                context);
    }
}

public class OrderStateMachine : MassTransitStateMachine<OrderState>
{
    private static readonly Uri InventoryQueue = new("queue:inventory");
    private static readonly Uri PaymentQueue = new($"queue:{Constants.Saga}");

    public State AwaitingPayment { get; private set; } = null!;
    public State StartingPayment { get; private set; } = null!;
    public State StartingPaymentCancellation { get; private set; } = null!;
    public State StartingInventory { get; private set; } = null!;
    public State AwaitingInventory { get; private set; } = null!;
    public State RecordingProcessing { get; private set; } = null!;
    public State ReadyForShipping { get; private set; } = null!;
    public State CapturingPayment { get; private set; } = null!;
    public State CancellingAfterCapture { get; private set; } = null!;
    public State Shipping { get; private set; } = null!;
    public State ShippingFailed { get; private set; } = null!;
    public State PaymentFailed { get; private set; } = null!;
    public State ClosingFailedPayment { get; private set; } = null!;
    public State CancellingInventory { get; private set; } = null!;
    public State CancellingPayment { get; private set; } = null!;
    public State CompletingInventory { get; private set; } = null!;
    public State CompletingPayment { get; private set; } = null!;

    public Event<OrderCreated> Created { get; private set; } = null!;
    public Event<PaymentAuthorized> Authorized { get; private set; } = null!;
    public Event<PaymentAuthorizationFailed> AuthorizationFailed { get; private set; } = null!;
    public Event<PaymentWorkflowReady> PaymentReady { get; private set; } = null!;
    public Event<OrderAwaitingInventoryRecorded> AwaitingInventoryRecorded { get; private set; } = null!;
    public Event<OrderProcessingRecorded> ProcessingRecorded { get; private set; } = null!;
    public Event<InventoryReserved> Allocated { get; private set; } = null!;
    public Event<ShippingApprovalRequested> ApproveShipping { get; private set; } = null!;
    public Event<OrderPaymentCaptured> Captured { get; private set; } = null!;
    public Event<OrderPaymentCaptureFailed> CaptureFailed { get; private set; } = null!;
    public Event<ShippingSucceeded> Shipped { get; private set; } = null!;
    public Event<ShippingFailed> ShipmentFailed { get; private set; } = null!;
    public Event<OrderCancellationRequested> Cancel { get; private set; } = null!;
    public Event<InventoryWorkflowClosed> InventoryClosed { get; private set; } = null!;
    public Event<PaymentWorkflowClosed> PaymentClosed { get; private set; } = null!;

    public OrderStateMachine()
    {
        InstanceState(x => x.CurrentState);
        Event(() => Created, x => x.CorrelateById(c => c.Message.CorrelationId));
        Configure(() => Authorized, waitForCreation: true);
        Configure(() => AuthorizationFailed, waitForCreation: true);
        Configure(() => PaymentReady);
        Configure(() => AwaitingInventoryRecorded);
        Configure(() => ProcessingRecorded);
        Configure(() => Allocated);
        Configure(() => ApproveShipping);
        Configure(() => Captured);
        Configure(() => CaptureFailed);
        Configure(() => Shipped);
        Configure(() => ShipmentFailed);
        Configure(() => Cancel, waitForCreation: true);
        Configure(() => InventoryClosed);
        Configure(() => PaymentClosed);

        Initially(When(Created)
            .Then(c =>
            {
                c.Saga.ProductId = c.Message.ProductId;
                c.Saga.Quantity = c.Message.Quantity;
                c.Saga.SubmittedAtUtc = DateTime.UtcNow;
            })
            .TransitionTo(AwaitingPayment));

        During(AwaitingPayment,
            When(Authorized)
                .Send(PaymentQueue, c => new PaymentWorkflowStarted(c.Message))
                .TransitionTo(StartingPayment),
            When(AuthorizationFailed)
                .TransitionTo(PaymentFailed)
                .Publish(c => new OrderFailed(c.Saga.CorrelationId, c.Message.Reason))
                .Finalize(),
            When(Cancel)
                .Publish(c => new OrderCancelled(c.Saga.CorrelationId))
                .Finalize());

        During(StartingPayment,
            When(PaymentReady)
                .Publish(c => new InventoryAllocationStarted(c.Saga.CorrelationId))
                .TransitionTo(StartingInventory),
            When(Cancel).TransitionTo(StartingPaymentCancellation));

        During(StartingPaymentCancellation, When(PaymentReady)
            .Send(PaymentQueue, c => new ClosePaymentWorkflow(c.Saga.CorrelationId, true))
            .TransitionTo(CancellingPayment));

        During(StartingInventory,
            When(AwaitingInventoryRecorded)
                .Send(InventoryQueue, c => new StartInventoryWorkflow(c.Saga.CorrelationId, c.Saga.ProductId, c.Saga.Quantity))
                .TransitionTo(AwaitingInventory),
            When(Cancel)
                .Send(PaymentQueue, c => new ClosePaymentWorkflow(c.Saga.CorrelationId, true))
                .TransitionTo(CancellingPayment));

        During(AwaitingInventory, When(Allocated)
            .Publish(c => new OrderProcessingStarted(c.Saga.CorrelationId))
            .TransitionTo(RecordingProcessing));

        During(RecordingProcessing, When(ProcessingRecorded).TransitionTo(ReadyForShipping));

        During(ReadyForShipping, When(ApproveShipping)
            .Send(PaymentQueue, c => new PaymentCaptureRequested(c.Saga.CorrelationId))
            .TransitionTo(CapturingPayment));

        During(CapturingPayment,
            When(Captured)
                .Publish(c => new OrderShippingStarted(c.Saga.CorrelationId))
                .TransitionTo(Shipping),
            When(CaptureFailed)
                .Send(InventoryQueue, c => new CloseInventoryWorkflow(c.Saga.CorrelationId, true))
                .TransitionTo(PaymentFailed),
            When(Cancel).TransitionTo(CancellingAfterCapture));

        During(CancellingAfterCapture,
            When(Captured)
                .Send(InventoryQueue, c => new CloseInventoryWorkflow(c.Saga.CorrelationId, true))
                .TransitionTo(CancellingInventory),
            When(CaptureFailed)
                .Send(InventoryQueue, c => new CloseInventoryWorkflow(c.Saga.CorrelationId, true))
                .TransitionTo(CancellingInventory));

        During(Shipping,
            When(ShipmentFailed)
                .Publish(c => new OrderShippingFailed(c.Saga.CorrelationId))
                .TransitionTo(ShippingFailed),
            When(Shipped)
                .Send(InventoryQueue, c => new CloseInventoryWorkflow(c.Saga.CorrelationId, false))
                .TransitionTo(CompletingInventory));

        During(ShippingFailed, When(ApproveShipping)
            .Publish(c => new OrderShippingStarted(c.Saga.CorrelationId))
            .TransitionTo(Shipping));

        During(AwaitingInventory, CancelInventory());
        During(RecordingProcessing, CancelInventory());
        During(ReadyForShipping, CancelInventory());
        During(Shipping, CancelInventory());
        During(ShippingFailed, CancelInventory());

        During(CancellingInventory, When(InventoryClosed)
            .Send(PaymentQueue, c => new ClosePaymentWorkflow(c.Saga.CorrelationId, true))
            .TransitionTo(CancellingPayment));

        During(CancellingPayment, When(PaymentClosed)
            .Publish(c => new OrderCancelled(c.Saga.CorrelationId))
            .Finalize());

        During(PaymentFailed,
            When(InventoryClosed)
                .Send(PaymentQueue, c => new ClosePaymentWorkflow(c.Saga.CorrelationId, true))
                .TransitionTo(ClosingFailedPayment));

        During(ClosingFailedPayment,
            When(PaymentClosed)
                .Publish(c => new OrderFailed(c.Saga.CorrelationId, "Payment capture failed."))
                .Finalize());

        During(CompletingInventory, When(InventoryClosed)
            .Send(PaymentQueue, c => new ClosePaymentWorkflow(c.Saga.CorrelationId, false))
            .TransitionTo(CompletingPayment));

        During(CompletingPayment, When(PaymentClosed)
            .Publish(c => new OrderCompleted(c.Saga.CorrelationId))
            .Finalize());

        OnUnhandledEvent(c => c.Ignore());
        SetCompletedWhenFinalized();
    }

    private EventActivityBinder<OrderState, OrderCancellationRequested> CancelInventory()
    {
        return When(Cancel)
            .Send(InventoryQueue, c => new CloseInventoryWorkflow(c.Saga.CorrelationId, true))
            .TransitionTo(CancellingInventory);
    }

    private void Configure<T>(Expression<Func<Event<T>>> message, bool waitForCreation = false) where T : class, IEvent
    {
        Event(message, x =>
        {
            x.CorrelateById(c => c.Message.CorrelationId);
            if (waitForCreation)
            {
                // The Orders outbox may still be delivering OrderCreated.
                x.OnMissingInstance(m => m.Fault());
            }
            else
            {
                x.OnMissingInstance(m => m.Discard());
            }
        });
    }
}
