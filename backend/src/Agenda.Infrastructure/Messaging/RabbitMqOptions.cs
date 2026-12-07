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

    /// <summary>Tempo máximo que uma publicação pode segurar a request (conexão + envio + confirmação).</summary>
    public int PublishTimeoutSeconds { get; set; } = 3;

    /// <summary>Nome da conexão exibido no painel do RabbitMQ (padrão: nome do processo).</summary>
    public string? ClientName { get; set; }
}
