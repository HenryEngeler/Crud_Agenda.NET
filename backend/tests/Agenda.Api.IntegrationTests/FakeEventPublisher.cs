using System.Collections.Concurrent;
using Agenda.Application.Abstractions;
using Agenda.Domain.Common;

namespace Agenda.Api.IntegrationTests;

/// <summary>Substitui o publicador real: guarda os eventos para os testes conferirem.</summary>
public sealed class FakeEventPublisher : IEventPublisher
{
    public ConcurrentQueue<IDomainEvent> Published { get; } = new();

    public Task PublishAsync(IReadOnlyCollection<IDomainEvent> events, CancellationToken ct)
    {
        foreach (var e in events)
            Published.Enqueue(e);
        return Task.CompletedTask;
    }
}
