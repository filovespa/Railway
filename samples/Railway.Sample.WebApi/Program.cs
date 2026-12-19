using Railway.AspNetCore;
using Railway.Sample.WebApi;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapPost("/members", (RegisterMemberRequest request) =>
{
    var validation = Email.CreateWithAllErrors(request.Email);
    return validation.ToHttpResult();
});

app.Run();

public sealed record RegisterMemberRequest(string Email);
