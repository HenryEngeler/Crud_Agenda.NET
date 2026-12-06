namespace Agenda.Infrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    /// <summary>Sem host configurado, a API usa o publicador que só loga (útil para rodar sem broker).</summary>
    public string? HostName { get; set; }

    public int Port { get; set; } = 5672;

    public string UserName { get; set; } = "guest";

    public string Password { get; set; } = "guest";

    public string VirtualHost { get; set; } = "/";
}
