using Agenda.Api.Contracts;
using Agenda.Application.Common.Models;
using Agenda.Application.Contacts;
using Agenda.Application.Contacts.Create;
using Agenda.Application.Contacts.Delete;
using Agenda.Application.Contacts.Queries;
using Agenda.Application.Contacts.ToggleFavorite;
using Agenda.Application.Contacts.Update;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

/// <summary>Agenda de contatos do usuário autenticado.</summary>
[ApiController]
[Authorize]
[Route("api/contacts")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class ContactsController(ISender sender) : ControllerBase
{
    private const string GetByIdRoute = "GetContactById";

    /// <summary>Lista os contatos com busca, ordenação e paginação. Favoritos vêm primeiro.</summary>
    /// <remarks>
    /// <c>search</c> procura em nome, e-mail e telefone; <c>sortBy</c>: name, email ou createdAt;
    /// <c>pageSize</c>: 1 a 50.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType<PagedResult<ContactDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ContactDto>>> List([FromQuery] GetContactsQuery query, CancellationToken ct)
        => await sender.Send(query, ct);

    /// <summary>Detalha um contato.</summary>
    [HttpGet("{id:guid}", Name = GetByIdRoute)]
    [ProducesResponseType<ContactDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContactDto>> GetById(Guid id, CancellationToken ct)
        => await sender.Send(new GetContactByIdQuery(id), ct);

    /// <summary>Cria um contato.</summary>
    [HttpPost]
    [ProducesResponseType<ContactDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateContactRequest request, CancellationToken ct)
    {
        var contact = await sender.Send(
            new CreateContactCommand(request.Name, request.Email, request.Phone, request.IsFavorite), ct);
        return CreatedAtRoute(GetByIdRoute, new { id = contact.Id }, contact);
    }

    /// <summary>Atualiza nome, e-mail e telefone (concorrência otimista via <c>version</c>).</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ContactDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ContactDto>> Update(Guid id, UpdateContactRequest request, CancellationToken ct)
        => await sender.Send(
            new UpdateContactCommand(id, request.Name, request.Email, request.Phone, request.Version!.Value), ct);

    /// <summary>Marca ou desmarca o contato como favorito.</summary>
    [HttpPatch("{id:guid}/favorite")]
    [ProducesResponseType<ContactDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContactDto>> ToggleFavorite(Guid id, CancellationToken ct)
        => await sender.Send(new ToggleFavoriteCommand(id), ct);

    /// <summary>Exclui o contato (o histórico é mantido).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await sender.Send(new DeleteContactCommand(id), ct);
        return NoContent();
    }

    /// <summary>Histórico de alterações do contato (gravado de forma assíncrona via RabbitMQ).</summary>
    [HttpGet("{id:guid}/history")]
    [ProducesResponseType<IReadOnlyList<ContactHistoryEntryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ContactHistoryEntryDto>>> History(Guid id, CancellationToken ct)
        => Ok(await sender.Send(new GetContactHistoryQuery(id), ct));
}
