using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderFlow.Contracts.Events;

namespace OrderFlow.Orchestrator.Sagas;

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
    public State AwaitingAuthorization { get; private set; } = null!;
    public State ApplyingAuthorization { get; private set; } = null!;
    public State Authorized { get; private set; } = null!;
    public State AuthorizationFailed { get; private set; } = null!;

    public Event<AuthorizePayment> AuthorizationRequested { get; private set; } = null!;
    public Event<PaymentAuthorized> AuthorizationConfirmed { get; private set; } = null!;
    public Event<PaymentAuthorizationFailed> AuthorizationRejected { get; private set; } = null!;

    public PaymentStateMachine()
    {
        InstanceState(state => state.CurrentState);
        Event(() => AuthorizationRequested, options => options.CorrelateById(context => context.Message.CorrelationId));
        Event(() => AuthorizationConfirmed, options => options.CorrelateById(context => context.Message.CorrelationId));
        Event(() => AuthorizationRejected, options => options.CorrelateById(context => context.Message.CorrelationId));

        Initially(
            When(AuthorizationRequested)
                .Then(context => context.Saga.EnsureOrderCorrelation(context.Message.CorrelationId))
                .TransitionTo(AwaitingAuthorization),
            ConfirmAuthorization(),
            RejectAuthorization());

        // ApplyingAuthorization is the state used by the previous payment-row workflow.
        During(AwaitingAuthorization, ApplyingAuthorization,
            Ignore(AuthorizationRequested),
            ConfirmAuthorization(),
            RejectAuthorization());

        During(AuthorizationFailed,
            Ignore(AuthorizationRequested),
            When(AuthorizationRejected)
                .Then(context => context.Saga.RecordAuthorizationFailure(context.Message)),
            ConfirmAuthorization());

        During(Authorized,
            Ignore(AuthorizationRequested),
            Ignore(AuthorizationConfirmed),
            Ignore(AuthorizationRejected));
    }

    private EventActivityBinder<PaymentState, PaymentAuthorized> ConfirmAuthorization()
    {
        return When(AuthorizationConfirmed)
            .Then(context => context.Saga.RecordAuthorization(context.Message))
            .TransitionTo(Authorized);
    }

    private EventActivityBinder<PaymentState, PaymentAuthorizationFailed> RejectAuthorization()
    {
        return When(AuthorizationRejected)
            .Then(context => context.Saga.RecordAuthorizationFailure(context.Message))
            .TransitionTo(AuthorizationFailed);
    }
}
