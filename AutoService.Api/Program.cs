using AutoService.Contracts.Interfaces;
using AutoService.Infrastructure.EfCore;
using AutoService.Infrastructure.EfCore.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;
using AutoService.Api.Middleware;
using AutoService.ServiceDefaults;
using AutoService.Api.Messaging;
using AutoService.Contracts.Messaging;
using MassTransit;
using RabbitMQ.Client;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

var connectionString = builder.Configuration.GetConnectionString("autoservice")
    ?? throw new InvalidOperationException("Connection string 'autoservice' was not found");

builder.Services.AddEfCoreInfrastructure(connectionString);

if (builder.Configuration.GetConnectionString("rabbitmq") is { } brokerConnectionString)
{
    var address = new Uri(brokerConnectionString);
    var broker = new ConnectionFactory { Uri = address };

    builder.Services.AddMassTransit(bus =>
    {
        bus.AddConsumer<RepairOrderConsumer>();
        bus.AddConsumer<RepairOrderReferencesConsumer>();
        bus.UsingRabbitMq((context, transport) =>
        {
            transport.Host(address, host =>
            {
                host.Username(broker.UserName);
                host.Password(broker.Password);
            });
            transport.ReceiveEndpoint(RepairOrderQueue.Name, endpoint =>
            {
                endpoint.UseMessageRetry(retry => retry.Interval(3, TimeSpan.FromSeconds(2)));
                endpoint.ConfigureConsumer<RepairOrderConsumer>(context);
                endpoint.ConfigureConsumer<RepairOrderReferencesConsumer>(context);
            });
        });
    });
}

// Add services to the container.
builder.Services.AddScoped<IClientService, AutoService.Application.Services.ClientService>();
builder.Services.AddScoped<IMechanicService, AutoService.Application.Services.MechanicService>();
builder.Services.AddScoped<IWorkTypeService, AutoService.Application.Services.WorkTypeService>();
builder.Services.AddScoped<ICarService, AutoService.Application.Services.CarService>();
builder.Services.AddScoped<IRepairOrderService, AutoService.Application.Services.RepairOrderService>();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter());
    });

WebApplication app = builder.Build();

app.MapDefaultEndpoints();

using (IServiceScope scope = app.Services.CreateScope())
{
    AutoServiceDbContext dbContext = scope.ServiceProvider.GetRequiredService<AutoServiceDbContext>();

    await dbContext.Database.MigrateAsync();
    await EfCoreDataSeeder.SeedAsync(dbContext);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "AutoService API v1");
    });
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
