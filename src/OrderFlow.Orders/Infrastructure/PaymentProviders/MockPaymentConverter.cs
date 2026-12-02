using OrderFlow.Application.Abstractions;
using OrderFlow.Contracts.Payments;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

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
