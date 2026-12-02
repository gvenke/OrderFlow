
namespace OrderFlow.SharedInfrastructure.ExceptionHandling;

public class BusinessRuleException : Exception
{
    public BusinessRuleException(string message) : base(message){ }
}
