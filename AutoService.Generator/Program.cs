using AutoService.Generator;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("rabbitmq")
    ?? throw new InvalidOperationException("Connection string 'rabbitmq' was not found");
var address = new Uri(connectionString);
var broker = new ConnectionFactory { Uri = address };

builder.Services.AddMassTransit(bus => bus.UsingRabbitMq((context, transport) =>
{
    transport.Host(address, host =>
    {
        host.Username(broker.UserName);
        host.Password(broker.Password);
    });
}));

builder.Services.AddHostedService<RepairOrderGenerator>();

await builder.Build().RunAsync();
