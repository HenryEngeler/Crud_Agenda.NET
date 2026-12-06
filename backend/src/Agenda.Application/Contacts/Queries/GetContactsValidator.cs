using FluentValidation;

namespace Agenda.Application.Contacts.Queries;

public sealed class GetContactsValidator : AbstractValidator<GetContactsQuery>
{
    public GetContactsValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("A página deve ser maior ou igual a 1.");
        RuleFor(x => x.PageSize).InclusiveBetween(1, GetContactsQuery.MaxPageSize)
            .WithMessage($"O tamanho da página deve estar entre 1 e {GetContactsQuery.MaxPageSize}.");
        RuleFor(x => x.SortBy).Must(s => s is not null && GetContactsQuery.AllowedSortFields.Contains(s))
            .WithMessage("Ordenação permitida: name, email ou createdAt.");
        RuleFor(x => x.Search).MaximumLength(GetContactsQuery.MaxSearchLength)
            .WithMessage($"A busca deve ter no máximo {GetContactsQuery.MaxSearchLength} caracteres.");
    }
}
