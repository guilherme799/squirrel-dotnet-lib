using System.Collections.Concurrent;
using System.Text.Json.Nodes;

namespace Squirrel.Lib.Orchestrator.Infra
{
  /// <summary>
  /// Acervo em memória dos cards do microserviço, um <see cref="EntityCollection"/> por card.
  /// </summary>
  /// <remarks>
  /// Registre como singleton: a orquestração registra os modelos como scoped, então o acervo
  /// precisa viver fora deles, ou cada requisição começaria com a base vazia. Derive para fazer
  /// uma carga inicial no construtor.
  /// </remarks>
  public class SquirrelDataStore
  {
    private readonly ConcurrentDictionary<string, EntityCollection> _collections =
      new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Devolve o acervo do card, criando-o vazio na primeira vez que for pedido.
    /// </summary>
    public EntityCollection Collection(string name)
      => _collections.GetOrAdd(name, key => new EntityCollection(key));

    /// <summary>
    /// Recusa a operação quando algum registro de <paramref name="collectionName"/> ainda aponta
    /// para <paramref name="id"/> em <paramref name="fieldName"/>.
    /// </summary>
    /// <remarks>
    /// Serve ao <c>EnsureCanDeleteAsync</c> do modelo: sem a checagem, excluir o registro deixaria
    /// o outro card apontando para algo que não existe mais.
    /// </remarks>
    /// <exception cref="SquirrelConflictException">Quando há registro apontando para o id.</exception>
    public void EnsureNotReferenced(string collectionName, string fieldName, string id, string message)
    {
      var referencing = Collection(collectionName).Any(
        item => string.Equals(item[fieldName]?.ToString(), id, StringComparison.Ordinal));

      if (referencing)
      {
        throw new SquirrelConflictException(message);
      }
    }
  }
}
