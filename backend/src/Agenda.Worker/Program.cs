using Agenda.Infrastructure;
using Agenda.Infrastructure.Messaging;

// Worker de auditoria: consome os eventos de contato do RabbitMQ e grava o histórico no PostgreSQL.
var builder = Host.CreateApplicationBuilder(args);

builder.Services
    .AddPersistence(builder.Configuration)
    .AddMessaging(builder.Configuration)
    .AddHostedService<AuditConsumerService>();

await builder.Build().RunAsync();
