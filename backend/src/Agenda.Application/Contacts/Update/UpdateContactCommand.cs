using MediatR;

namespace Agenda.Application.Contacts.Update;

/// <param name="Version">Versão lida pelo cliente (concorrência otimista, regra C7).</param>
public sealed record UpdateContactCommand(Guid Id, string? Name, string? Email, string? Phone, uint Version)
    : IRequest<ContactDto>;
