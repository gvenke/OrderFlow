
namespace OrderFlow.SharedInfrastructure.ExceptionHandling;

public class DomainValidationException : Exception
{
    public DomainValidationException(string message) : base(message) { }
}