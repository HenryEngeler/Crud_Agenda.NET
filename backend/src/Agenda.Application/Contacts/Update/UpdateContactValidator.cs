using Agenda.Application.Common.Validation;
using Agenda.Domain.ValueObjects;
using FluentValidation;

namespace Agenda.Application.Contacts.Update;

public sealed class UpdateContactValidator : AbstractValidator<UpdateContactCommand>
{
    public UpdateContactValidator()
    {
        RuleFor(x => x.Name).MustSatisfy(v => PersonName.Create(v));
        RuleFor(x => x.Email).MustSatisfy(v => EmailAddress.Create(v));
        RuleFor(x => x.Phone).MustSatisfy(v => PhoneNumber.Create(v));
    }
}
