using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Squirrel.Lib.Orchestrator.Infra
{
  /// <summary>
  /// Converte as recusas do <see cref="SquirrelModel"/> em resposta HTTP no formato
  /// <c>problem+json</c>: <see cref="SquirrelValidationException"/> vira <c>400</c> e
  /// <see cref="SquirrelConflictException"/> vira <c>409</c>.
  /// </summary>
  /// <remarks>
  /// Registrado por <see cref="Extensions.AddOrchestrator{TMessageHandler}"/>, porque o CRUD do
  /// <see cref="SquirrelController{TModel}"/> não captura exceção: sem o filtro, toda recusa de
  /// payload viraria 500, contrariando os 400 que os próprios endpoints declaram.
  /// <para>
  /// Filtro do MVC, e não <c>UseExceptionHandler</c>, por dois motivos: o middleware registra
  /// toda exceção que passa por ele como erro, com pilha completa, e recusa de payload é
  /// situação corriqueira de cliente; e ele depende da ordem do pipeline, que é montada pelo
  /// microserviço. Qualquer outra exceção segue adiante, sem tratamento, para virar 500.
  /// </para>
  /// </remarks>
  public sealed class SquirrelExceptionFilter : IExceptionFilter
  {
    private readonly ProblemDetailsFactory _problemDetailsFactory;

    public SquirrelExceptionFilter(ProblemDetailsFactory problemDetailsFactory)
    {
      ArgumentNullException.ThrowIfNull(problemDetailsFactory);

      _problemDetailsFactory = problemDetailsFactory;
    }

    public void OnException(ExceptionContext context)
    {
      ArgumentNullException.ThrowIfNull(context);

      var (status, title) = context.Exception switch
      {
        SquirrelValidationException => (StatusCodes.Status400BadRequest, "Requisição recusada pelo card."),
        SquirrelConflictException => (StatusCodes.Status409Conflict, "Conflito com o estado atual do card."),
        _ => (0, string.Empty)
      };

      if (status == 0)
      {
        return;
      }

      var problemDetails = _problemDetailsFactory.CreateProblemDetails(
        context.HttpContext,
        statusCode: status,
        title: title,
        detail: context.Exception.Message);

      context.Result = new ObjectResult(problemDetails)
      {
        StatusCode = status,
        ContentTypes = { "application/problem+json" }
      };

      context.ExceptionHandled = true;
    }
  }
}
