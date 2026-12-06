using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace Agenda.Api.Errors;

/// <summary>
/// Normaliza erros de model binding (JSON inválido, tipo errado, campo obrigatório) para o mesmo formato
/// dos erros de validação: chaves camelCase iguais aos campos, mensagens em pt-BR, sem nomes de tipos .NET.
/// </summary>
public static class InvalidModelStateResponse
{
    public const string InvalidFormatMessage = "Valor em formato inválido.";

    public static IActionResult Create(ActionContext context)
    {
        var bodyParameters = context.ActionDescriptor.Parameters.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var errors = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .Select(entry => (Key: NormalizeKey(entry.Key), Messages: entry.Value!.Errors.Select(Message).Distinct().ToArray()))
            .ToList();

        // "The request field is required." aparece junto com o erro real quando o corpo não desserializa: descarta.
        if (errors.Count > 1)
            errors.RemoveAll(e => bodyParameters.Contains(e.Key) || e.Key.Length == 0);

        var modelState = new ModelStateDictionary();
        foreach (var (key, messages) in errors)
            foreach (var message in messages)
                modelState.AddModelError(key, message);

        var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problem = factory.CreateValidationProblemDetails(
            context.HttpContext, modelState, StatusCodes.Status400BadRequest, title: "Dados inválidos.");

        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    }

    /// <summary>"$.isFavorite" → "isFavorite"; "Descending" → "descending"; "$" → "".</summary>
    private static string NormalizeKey(string key)
    {
        var trimmed = key.StartsWith('$') ? key.TrimStart('$').TrimStart('.') : key;
        return string.Join('.', trimmed.Split('.', StringSplitOptions.RemoveEmptyEntries).Select(JsonNamingPolicy.CamelCase.ConvertName));
    }

    private static string Message(ModelError error)
        => error.Exception is not null || string.IsNullOrWhiteSpace(error.ErrorMessage)
            ? InvalidFormatMessage
            : error.ErrorMessage;

    /// <summary>Mensagens padrão do model binding em pt-BR.</summary>
    public static void Localize(DefaultModelBindingMessageProvider messages)
    {
        messages.SetAttemptedValueIsInvalidAccessor((_, _) => InvalidFormatMessage);
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(_ => InvalidFormatMessage);
        messages.SetUnknownValueIsInvalidAccessor(_ => InvalidFormatMessage);
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => InvalidFormatMessage);
        messages.SetValueIsInvalidAccessor(_ => InvalidFormatMessage);
        messages.SetValueMustBeANumberAccessor(_ => "O valor deve ser um número.");
        messages.SetNonPropertyValueMustBeANumberAccessor(() => "O valor deve ser um número.");
        messages.SetValueMustNotBeNullAccessor(_ => "O valor não pode ser nulo.");
        messages.SetMissingBindRequiredValueAccessor(_ => "Campo obrigatório.");
        messages.SetMissingKeyOrValueAccessor(() => "Campo obrigatório.");
        messages.SetMissingRequestBodyRequiredValueAccessor(() => "O corpo da requisição é obrigatório.");
    }
}
