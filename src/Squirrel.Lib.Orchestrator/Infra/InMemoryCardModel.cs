using System.Text.Json.Nodes;

namespace Squirrel.Lib.Orchestrator.Infra
{
  /// <summary>
  /// Modelo de card guardado em memória, no <see cref="SquirrelDataStore"/> do microserviço.
  /// </summary>
  /// <remarks>
  /// Opção pronta para quem não quer banco: ao microserviço resta declarar título, descrição e
  /// a lista de campos, e sobrescrever os ganchos que a regra do card pedir.
  /// </remarks>
  /// <example>
  /// <code>
  /// public sealed class PedidosModel : InMemoryCardModel
  /// {
  ///   public PedidosModel(SquirrelDataStore store) : base(store, "pedidos") { }
  ///
  ///   protected override string Title =&gt; "Pedidos";
  ///
  ///   protected override string Description =&gt; "Gestão de pedidos.";
  ///
  ///   protected override IReadOnlyList&lt;FieldDefinition&gt; Fields { get; } =
  ///   [
  ///     new() { Name = IdProperty, Kind = FieldKind.Text, Description = "Identificador.", ReadOnly = true },
  ///     new() { Name = "cliente", Kind = FieldKind.Text, Description = "Nome do cliente.", Required = true }
  ///   ];
  /// }
  /// </code>
  /// </example>
  public abstract class InMemoryCardModel : SquirrelFieldModel
  {
    protected InMemoryCardModel(SquirrelDataStore store, string collectionName)
    {
      ArgumentNullException.ThrowIfNull(store);

      Store = store;
      Collection = store.Collection(collectionName);
    }

    /// <summary>Acervo completo, para alcançar os cards referenciados por este.</summary>
    protected SquirrelDataStore Store { get; }

    /// <summary>Acervo dos registros deste card.</summary>
    protected EntityCollection Collection { get; }

    public override Task<IReadOnlyList<JsonObject>> GetAllAsync(CancellationToken cancellationToken)
      => Task.FromResult(Collection.GetAll());

    public override Task<JsonObject?> GetOneAsync(string id, CancellationToken cancellationToken)
      => Task.FromResult(Collection.Find(id));

    protected override Task<JsonObject> InsertAsync(JsonObject entity, CancellationToken cancellationToken)
    {
      var id = Collection.NextId();

      // Reconstruído com o id na frente, e não com um Add no fim, para que o identificador
      // abra o JSON devolvido.
      var created = new JsonObject
      {
        [IdProperty] = id
      };

      foreach (var property in entity)
      {
        // DeepClone porque um JsonNode só aceita um pai: mover a propriedade direto para outro
        // objeto lançaria InvalidOperationException.
        created[property.Key] = property.Value?.DeepClone();
      }

      Collection.Save(id, created);

      return Task.FromResult(created);
    }

    protected override Task<JsonObject> ReplaceAsync(
      string id,
      JsonObject entity,
      CancellationToken cancellationToken)
    {
      Collection.Save(id, entity);

      return Task.FromResult(entity);
    }

    protected override Task<JsonObject?> RemoveAsync(string id, CancellationToken cancellationToken)
      => Task.FromResult(Collection.Remove(id));

    protected override Task<bool> IsValueTakenAsync(
      FieldDefinition field,
      string value,
      string? currentId,
      CancellationToken cancellationToken)
    {
      ArgumentNullException.ThrowIfNull(field);

      var taken = Collection.Any(other =>
        !string.Equals(other[IdProperty]?.GetValue<string>(), currentId, StringComparison.Ordinal)
        && string.Equals(other[field.Name]?.ToString(), value, StringComparison.OrdinalIgnoreCase));

      return Task.FromResult(taken);
    }

    protected override Task<bool> ReferenceExistsAsync(
      string referencedCollection,
      string id,
      CancellationToken cancellationToken)
      => Task.FromResult(Store.Collection(referencedCollection).Contains(id));
  }
}
