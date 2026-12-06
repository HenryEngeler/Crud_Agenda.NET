namespace Agenda.Application.Abstractions;

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
}
