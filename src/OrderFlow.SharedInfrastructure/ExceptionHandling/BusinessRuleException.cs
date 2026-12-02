
namespace OrderFlow.SharedInfrastructure.ExceptionHandling;

public class BusinessRuleException(string message) : Exception(message)
{
}
