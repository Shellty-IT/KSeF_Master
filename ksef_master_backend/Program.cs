// Program.cs
using KSeF.Backend.Infrastructure.Extensions;
using KSeF.Backend.Models.Common;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.AddAppConfiguration();
builder.AddDatabase();
builder.AddAppAuthentication();
builder.AddHttpClients();
builder.AddAppServices();
builder.AddSwagger();
builder.AddAppCors();

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
        new BadRequestObjectResult(ApiResponse.Fail(string.Join("; ", context.ModelState.Values
            .SelectMany(entry => entry.Errors)
            .Select(error => error.ErrorMessage)
            .Distinct()))));

var app = builder.Build();

app.InitializeDatabase();
if (app.Environment.IsDevelopment())
    app.UseSwaggerUI();
app.UseAppMiddleware();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthEndpoints();

var port = Environment.GetEnvironmentVariable("PORT") ?? "8080";
var url = $"http://0.0.0.0:{port}";

app.Logger.LogInformation("KSeF Backend API starting on: {Url}", url);
app.Logger.LogInformation("Swagger: {Url}/swagger", url);

app.Run(url);
