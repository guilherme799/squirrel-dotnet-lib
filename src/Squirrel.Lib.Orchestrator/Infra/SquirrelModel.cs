using System.Text.Json.Nodes;

namespace Squirrel.Lib.Orchestrator.Infra
{
  /// <summary>
  /// Fonte de dados de um card. O microserviço implementa um modelo por card exposto
  /// e o serve por um <see cref="SquirrelController{TModel}"/>.
  /// </summary>
  /// <remarks>
  /// Para recusar uma operação, lance <see cref="SquirrelValidationException"/>, que o
  /// <see cref="SquirrelExceptionFilter"/> converte em <c>400</c>, ou
  /// <see cref="SquirrelConflictException"/>, que vira <c>409</c>. Registro inexistente não é
  /// exceção: devolver <c>null</c> já rende o <c>404</c>.
  /// </remarks>
  public abstract class SquirrelModel
  {
    /// <summary>
    /// Schema do card, para o consumidor montar formulário e validação.
    /// </summary>
    public abstract Task<JsonObject> GetSchemaAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Lista todos os registros do card.
    /// </summary>
    public abstract Task<IReadOnlyList<JsonObject>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Busca um registro pelo identificador.
    /// </summary>
    /// <returns><c>null</c> quando não existe registro com esse identificador.</returns>
    public abstract Task<JsonObject?> GetOneAsync(string id, CancellationToken cancellationToken);

    /// <summary>
    /// Cria um registro.
    /// </summary>
    /// <returns>O registro criado, incluindo o identificador gerado.</returns>
    public abstract Task<JsonObject> AddAsync(JsonObject entity, CancellationToken cancellationToken);

    /// <summary>
    /// Aplica alteração parcial em um registro: apenas as propriedades presentes em
    /// <paramref name="changes"/> são alteradas, as ausentes permanecem como estão.
    /// </summary>
    /// <returns><c>null</c> quando não existe registro com esse identificador.</returns>
    public abstract Task<JsonObject?> UpdateAsync(string id, JsonObject changes, CancellationToken cancellationToken);

    /// <summary>
    /// Remove um registro pelo identificador.
    /// </summary>
    /// <returns>O registro removido, ou <c>null</c> quando não existia.</returns>
    public abstract Task<JsonObject?> DeleteAsync(string id, CancellationToken cancellationToken);
  }
}
