IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);

IResourceBuilder<MySqlServerResource> mysql = builder.AddMySql("mysql").WithLifetime(ContainerLifetime.Persistent);

IResourceBuilder<MySqlDatabaseResource> database = mysql.AddDatabase("autoservice");

var rabbitmq = builder.AddRabbitMQ("rabbitmq").WithManagementPlugin();

var api = builder.AddProject<Projects.AutoService_Api>("api")
    .WithHttpHealthCheck("/health")
    .WithReference(database).WaitFor(database)
    .WithReference(rabbitmq).WaitFor(rabbitmq);

builder.AddProject<Projects.AutoService_Generator>("generator")
    .WithReference(rabbitmq).WaitFor(rabbitmq)
    .WaitFor(api);

builder.Build().Run();
