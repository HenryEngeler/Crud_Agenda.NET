using Agenda.Application.Abstractions;
using Agenda.Application.Common.Exceptions;
using Agenda.Application.Contacts;
using Agenda.Application.Contacts.Create;
using Agenda.Application.Contacts.Queries;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace Agenda.Application.Tests;

public class DependencyInjectionTests
{
    private readonly IContactRepository _repo = Substitute.For<IContactRepository>();
    private readonly IContactQueries _queries = Substitute.For<IContactQueries>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private IMediator BuildMediator()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddSingleton(_repo);
        services.AddSingleton(_queries);
        services.AddSingleton(_currentUser);
        services.AddSingleton(Substitute.For<IUserRepository>());
        services.AddSingleton(Substitute.For<IUnitOfWork>());
        services.AddSingleton(Substitute.For<IEventPublisher>());
        services.AddSingleton(Substitute.For<IPasswordHasher>());
        services.AddSingleton(Substitute.For<ITokenService>());
        services.AddSingleton(Substitute.For<IDateTimeProvider>());
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true })
            .CreateScope().ServiceProvider.GetRequiredService<IMediator>();
    }

    [Fact]
    public async Task Resolve_IMediator_e_os_handlers()
    {
        var userId = Guid.NewGuid();
        var id = Guid.NewGuid();
        _currentUser.UserId.Returns(userId);
        var dto = new ContactDto(id, "Ana Maria", "ana@mail.com", "11912345678", "(11) 91234-5678", false, DateTime.UtcNow, null, 1u);
        _queries.GetByIdAsync(userId, id, Arg.Any<CancellationToken>()).Returns(dto);

        var result = await BuildMediator().Send(new GetContactByIdQuery(id));

        result.ShouldBe(dto);
    }

    [Fact]
    public async Task Pipeline_valida_antes_do_handler()
    {
        var ex = await Should.ThrowAsync<RequestValidationException>(
            () => BuildMediator().Send(new CreateContactCommand("Al", "x", "1", false)));

        ex.Errors.Keys.ShouldBe(["name", "email", "phone"], ignoreOrder: true);
        _repo.ReceivedCalls().ShouldBeEmpty();
    }
}
