using Railway.AspNetCore;
using Railway.Sample.WebApi;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapPost("/members", (RegisterMemberRequest request) =>
    Email.CreateWithAllErrors(request.Email).ToHttpResult());

app.Run();

public sealed record RegisterMemberRequest(string Email);
