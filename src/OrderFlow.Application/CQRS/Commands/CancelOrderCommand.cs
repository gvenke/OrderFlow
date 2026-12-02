using System;
using System.Collections.Generic;
using System.Text;

namespace OrderFlow.Application.CQRS;

public record CancelOrderCommand(int Id);
