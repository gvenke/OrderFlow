using System;
using System.Collections.Generic;
using System.Text;

namespace OrderFlow.SharedInfrastructure.ExceptionHandling
{
    public class DownstreamCallException(string message) : Exception(message)
    {
    }
}
