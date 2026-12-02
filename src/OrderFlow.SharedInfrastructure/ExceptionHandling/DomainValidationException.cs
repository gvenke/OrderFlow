
namespace OrderFlow.SharedInfrastructure.ExceptionHandling;

public class DomainValidationException(string message) : Exception(message)
{
}