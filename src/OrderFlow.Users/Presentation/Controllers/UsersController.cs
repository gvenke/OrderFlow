using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using OrderFlow.SharedContracts.Requests;
using OrderFlow.SharedContracts.Responses;
using OrderFlow.Users.Application.CQRS;

namespace OrderFlow.Users.Presentation.Controllers;

[ApiController]
[Route("api/v1/users")]
public class UsersController() : ControllerBase
{
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, LoginHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new LoginCommand(request.UserName, request.Password), cancellationToken);
        return result is null ? Unauthorized() : Ok(new LoginResponse(result.UserName, result.LoginTime, result.Roles));
    }
}

