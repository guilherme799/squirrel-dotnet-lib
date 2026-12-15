using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Squirrel.Lib.Orchestrator.Infra
{
  /// <summary>
  /// Acervo em memória dos registros de um card, indexado pelo identificador.
  /// </summary>
  /// <remarks>
  /// Clona o registro na entrada e na saída: <see cref="JsonObject"/> é mutável, então devolver
  /// a instância guardada deixaria qualquer chamador alterar o acervo sem passar pela validação
  /// do <see cref="SquirrelFieldModel"/>.
  /// </remarks>
  public sealed class EntityCollection
  {
    private readonly ConcurrentDictionary<string, JsonObject> _items = new(StringComparer.Ordinal);

    private int _lastId;

    public EntityCollection(string name)
    {
      ArgumentException.ThrowIfNullOrWhiteSpace(name);

      Name = name;
    }

    /// <summary>Nome do acervo dentro do <see cref="SquirrelDataStore"/>.</summary>
    public string Name { get; }

    /// <summary>Quantidade de registros no acervo.</summary>
    public int Count => _items.Count;

    /// <summary>
    /// Reserva o próximo identificador da sequência.
    /// </summary>
    public string NextId()
      => Interlocked.Increment(ref _lastId).ToString(CultureInfo.InvariantCulture);

    public bool Contains(string id) => _items.ContainsKey(id);

    /// <summary>
    /// Lista os registros na ordem em que entraram no acervo.
    /// </summary>
    public IReadOnlyList<JsonObject> GetAll()
      => _items
        .OrderBy(item => SequenceOf(item.Key))
        .Select(item => Clone(item.Value))
        .ToList();

    public JsonObject? Find(string id)
      => _items.TryGetValue(id, out var item) ? Clone(item) : null;

    /// <summary>
    /// Grava o registro, criando ou substituindo o que estiver sob o mesmo identificador.
    /// </summary>
    public void Save(string id, JsonObject entity)
    {
      ArgumentNullException.ThrowIfNull(entity);

      _items[id] = Clone(entity);
    }

    /// <summary>
    /// Remove o registro e devolve o que foi removido, ou <c>null</c> quando não existia.
    /// </summary>
    public JsonObject? Remove(string id)
      => _items.TryRemove(id, out var removed) ? removed : null;

    /// <summary>
    /// Indica se algum registro satisfaz o predicado. Usado nas checagens de valor único e de
    /// referência; o predicado recebe a instância guardada e deve apenas ler.
    /// </summary>
    public bool Any(Func<JsonObject, bool> predicate)
    {
      ArgumentNullException.ThrowIfNull(predicate);

      return _items.Values.Any(predicate);
    }

    private static JsonObject Clone(JsonObject entity) => (JsonObject)entity.DeepClone();

    private static long SequenceOf(string id)
      => long.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var sequence)
        ? sequence
        : long.MaxValue;
  }
}
