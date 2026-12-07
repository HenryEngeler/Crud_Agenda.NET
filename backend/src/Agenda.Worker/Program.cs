using Agenda.Infrastructure;

// Worker de auditoria: consome os eventos de contato do RabbitMQ e grava o histórico no PostgreSQL.
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddAuditWorker(builder.Configuration);

await builder.Build().RunAsync();
