using OrderFlow.Contracts.Requests;
using OrderFlow.Contracts.Constants;

namespace OrderFlow.Infrastructure.PaymentProviders
{
    public class MockPaymentConverter : PaymentConverterBase<MockPaymentDto>
    {
        protected override Task<RecordPaymentRequest> ConvertToRequest(MockPaymentDto data, CancellationToken cancellationToken)
        {
            throw new NotImplementedException();
        }

       
    }

    public record MockPaymentDto(PaymentStatus Status, string Description);
}