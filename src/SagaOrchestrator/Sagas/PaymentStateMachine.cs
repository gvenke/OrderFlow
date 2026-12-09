using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderFlow.SharedContracts.Events;

namespace SagaOrchestrator.Sagas;

public class PaymentState : SagaStateMachineInstance
{
    public Guid CorrelationId { get; set; }
    public string CurrentState { get; set; } = null!;
    public Guid PaymentId { get; set; }
    public Guid? OrderCorrelationId { get; set; }
    public string? ProviderPaymentId { get; set; }
    public decimal? AuthorizedAmount { get; set; }
    public string? Currency { get; set; }
    public DateTimeOffset? CaptureBefore { get; set; }
    public string? AuthorizationFailureReason { get; set; }

    public void EnsureOrderCorrelation(Guid orderCorrelationId)
    {
        if (orderCorrelationId == Guid.Empty || CorrelationId != orderCorrelationId)
            throw new InvalidOperationException("The payment message does not identify the expected order.");
    }

    public void RecordAuthorization(PaymentAuthorized message)
    {
        EnsureOrderCorrelation(message.CorrelationId);
        ProviderPaymentId = message.ProviderPaymentId;
        AuthorizedAmount = message.AuthorizedAmount;
        Currency = message.Currency;
        CaptureBefore = message.CaptureBefore;
        AuthorizationFailureReason = null;
    }

    public void RecordAuthorizationFailure(PaymentAuthorizationFailed message)
    {
        EnsureOrderCorrelation(message.CorrelationId);
        AuthorizationFailureReason = message.Reason;
    }
}

public class PaymentStateMap : SagaClassMap<PaymentState>
{
    protected override void Configure(EntityTypeBuilder<PaymentState> entity, ModelBuilder model)
    {
        entity.ToTable("PaymentSagaStates");
        entity.Property(state => state.CurrentState).HasMaxLength(64).IsRequired();
        entity.Property(state => state.ProviderPaymentId).HasMaxLength(255);
        entity.Property(state => state.AuthorizedAmount).HasPrecision(18, 2);
        entity.Property(state => state.Currency).HasMaxLength(3);
        entity.Property(state => state.AuthorizationFailureReason).HasMaxLength(500);
    }
}

public class PaymentStateMachine : MassTransitStateMachine<PaymentState>
{
    private static readonly Uri PaymentsQueue = new($"queue:{OrderFlow.SharedContracts.Constants.Constants.Payments}");

    public State Authorized { get; private set; } = null!;
    public State Capturing { get; private set; } = null!;
    public State PaymentCapture { get; private set; } = null!;
    public State CaptureFailed { get; private set; } = null!;
    public State Settling { get; private set; } = null!;

    public Event<PaymentWorkflowStarted> Start { get; private set; } = null!;
    public Event<PaymentCaptureRequested> Capture { get; private set; } = null!;
    public Event<PaymentCaptured> Captured { get; private set; } = null!;
    public Event<PaymentCaptureFailed> CaptureRejected { get; private set; } = null!;
    public Event<ClosePaymentWorkflow> Close { get; private set; } = null!;
    public Event<PaymentSettled> Settled { get; private set; } = null!;

    public PaymentStateMachine()
    {
        InstanceState(x => x.CurrentState);
        Event(() => Start, x => x.CorrelateById(c => c.Message.CorrelationId));
        Event(() => Capture, x => x.CorrelateById(c => c.Message.CorrelationId));
        Event(() => Captured, x => x.CorrelateById(c => c.Message.CorrelationId));
        Event(() => CaptureRejected, x => x.CorrelateById(c => c.Message.CorrelationId));
        Event(() => Close, x => x.CorrelateById(c => c.Message.CorrelationId));
        Event(() => Settled, x => x.CorrelateById(c => c.Message.CorrelationId));

        Initially(When(Start)
            .Then(c => c.Saga.RecordAuthorization(c.Message.Authorization))
            .Publish(c => new PaymentWorkflowReady(c.Saga.CorrelationId))
            .TransitionTo(Authorized));

        During(Authorized, When(Capture)
            .Send(PaymentsQueue, c => new CaptureAuthorizedPayment(
                c.Saga.CorrelationId, c.Saga.ProviderPaymentId!, c.Saga.AuthorizedAmount!.Value, c.Saga.CaptureBefore!.Value))
            .TransitionTo(Capturing));

        During(Capturing,
            When(Captured)
                .Then(c => c.Saga.PaymentId = c.Message.PaymentId)
                .Publish(c => new OrderPaymentCaptured(c.Saga.CorrelationId))
                .TransitionTo(PaymentCapture),
            When(CaptureRejected)
                .Publish(c => new OrderPaymentCaptureFailed(c.Saga.CorrelationId, c.Message.Reason))
                .TransitionTo(CaptureFailed));

        During(Authorized, PaymentCapture, CaptureFailed,
            When(Close, c => c.Message.Cancel)
                .Send(PaymentsQueue, c => new SettleCancelledPayment(c.Saga.CorrelationId, c.Saga.ProviderPaymentId!))
                .TransitionTo(Settling));

        During(PaymentCapture, When(Close, c => !c.Message.Cancel)
            .Publish(c => new PaymentWorkflowClosed(c.Saga.CorrelationId))
            .Finalize());

        During(Settling, When(Settled)
            .Publish(c => new PaymentWorkflowClosed(c.Saga.CorrelationId))
            .Finalize());

        OnUnhandledEvent(c => c.Ignore());
        SetCompletedWhenFinalized();
    }
}
