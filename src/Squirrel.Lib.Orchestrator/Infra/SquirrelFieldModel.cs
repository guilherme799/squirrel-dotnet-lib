using System.Globalization;
using System.Net.Mail;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Squirrel.Lib.Orchestrator.Infra
{
  /// <summary>
  /// Modelo de card descrito por uma lista de <see cref="FieldDefinition"/>: deriva dela o schema
  /// publicado e a validação de tudo que chega no corpo das requisições, e delega a persistência
  /// para a camada de armazenamento.
  /// </summary>
  /// <remarks>
  /// O microserviço normalmente não deriva daqui direto: <see cref="InMemoryCardModel"/> já
  /// resolve o armazenamento, bastando declarar <see cref="Title"/>, <see cref="Description"/> e
  /// <see cref="Fields"/>. Derive desta classe para guardar os registros em outro lugar, como um
  /// banco atrás de um ORM, implementando os cinco membros de persistência.
  /// <para>
  /// A validação acontece em duas fases, e a divisão é o que permite trocar o armazenamento: a
  /// primeira normaliza os valores recebidos sem consultar nada, e a segunda, assíncrona,
  /// verifica o que só o acervo sabe responder — se a referência existe e se o valor único já
  /// está tomado.
  /// </para>
  /// </remarks>
  public abstract class SquirrelFieldModel : SquirrelModel
  {
    /// <summary>Nome da propriedade que carrega o identificador do registro.</summary>
    public const string IdProperty = "id";

    /// <summary>Título do card, usado no schema e nas mensagens de recusa.</summary>
    protected abstract string Title { get; }

    /// <summary>Descrição do card, usada no schema.</summary>
    protected abstract string Description { get; }

    /// <summary>Campos do card, na ordem em que aparecem no schema.</summary>
    protected abstract IReadOnlyList<FieldDefinition> Fields { get; }

    public override Task<JsonObject> GetSchemaAsync(CancellationToken cancellationToken)
      => Task.FromResult(CardSchema.Build(Title, Description, Fields));

    public override async Task<JsonObject> AddAsync(JsonObject entity, CancellationToken cancellationToken)
    {
      ArgumentNullException.ThrowIfNull(entity);

      var created = new JsonObject();

      Apply(entity, created);
      ApplyDefaults(created);
      EnsureRequiredFilled(created);

      // touched null: na criação todo campo com valor é novo, inclusive o que veio de ApplyDefaults.
      await EnsureConstraintsAsync(created, currentId: null, touched: null, cancellationToken);

      return await InsertAsync(created, cancellationToken);
    }

    public override async Task<JsonObject?> UpdateAsync(
      string id,
      JsonObject changes,
      CancellationToken cancellationToken)
    {
      ArgumentNullException.ThrowIfNull(changes);

      var updated = await GetOneAsync(id, cancellationToken);

      if (updated is null)
      {
        return null;
      }

      var touched = Apply(changes, updated);

      EnsureRequiredFilled(updated);

      // Só o que a requisição mexeu é verificado contra o acervo: revalidar campo intocado
      // renderia uma consulta por referência a cada PATCH, sem chance de resultado diferente.
      await EnsureConstraintsAsync(updated, id, touched, cancellationToken);

      return await ReplaceAsync(id, updated, cancellationToken);
    }

    public override async Task<JsonObject?> DeleteAsync(string id, CancellationToken cancellationToken)
    {
      var current = await GetOneAsync(id, cancellationToken);

      if (current is null)
      {
        return null;
      }

      await EnsureCanDeleteAsync(current, cancellationToken);

      return await RemoveAsync(id, cancellationToken);
    }

    /// <summary>
    /// Grava um registro novo e devolve o que ficou guardado, com o identificador atribuído pelo
    /// armazenamento.
    /// </summary>
    /// <remarks>
    /// O identificador sai daqui, e não de um gancho chamado antes, porque nem todo armazenamento
    /// consegue reservá-lo de antemão: coluna de identidade só revela o valor depois do insert.
    /// </remarks>
    protected abstract Task<JsonObject> InsertAsync(JsonObject entity, CancellationToken cancellationToken);

    /// <summary>
    /// Substitui o registro já validado e devolve o que ficou guardado.
    /// </summary>
    protected abstract Task<JsonObject> ReplaceAsync(
      string id,
      JsonObject entity,
      CancellationToken cancellationToken);

    /// <summary>
    /// Remove o registro e devolve o que foi removido.
    /// </summary>
    protected abstract Task<JsonObject?> RemoveAsync(string id, CancellationToken cancellationToken);

    /// <summary>
    /// Indica se outro registro do card já usa <paramref name="value"/> em
    /// <paramref name="field"/>.
    /// </summary>
    /// <param name="field">Campo declarado como <see cref="FieldDefinition.Unique"/>.</param>
    /// <param name="value">Valor recebido na requisição.</param>
    /// <param name="currentId">
    /// Registro a ignorar na busca, por ser o próprio que está sendo alterado. <c>null</c> na
    /// criação, quando ainda não há registro a ignorar.
    /// </param>
    /// <param name="cancellationToken">Cancelado no encerramento da requisição.</param>
    protected abstract Task<bool> IsValueTakenAsync(
      FieldDefinition field,
      string value,
      string? currentId,
      CancellationToken cancellationToken);

    /// <summary>
    /// Indica se <paramref name="id"/> existe no conjunto de registros apontado por um campo
    /// <see cref="FieldKind.Reference"/>.
    /// </summary>
    protected abstract Task<bool> ReferenceExistsAsync(
      string referencedCollection,
      string id,
      CancellationToken cancellationToken);

    /// <summary>
    /// Preenche os campos que o card assume por conta própria quando a criação não os informa.
    /// </summary>
    /// <remarks>
    /// Síncrono de propósito: valor assumido é constante ou data corrente, nunca consulta.
    /// </remarks>
    protected virtual void ApplyDefaults(JsonObject entity)
    {
    }

    /// <summary>
    /// Regra de negócio do card, verificada na criação e na alteração, depois das referências e
    /// dos campos únicos.
    /// </summary>
    /// <param name="entity">Registro já normalizado, como vai ficar gravado.</param>
    /// <param name="currentId">
    /// Identificador do registro alterado, ou <c>null</c> na criação.
    /// </param>
    /// <param name="cancellationToken">Cancelado no encerramento da requisição.</param>
    protected virtual Task ValidateAsync(
      JsonObject entity,
      string? currentId,
      CancellationToken cancellationToken)
      => Task.CompletedTask;

    /// <summary>
    /// Recusa a exclusão do registro quando ela deixaria o acervo inconsistente.
    /// </summary>
    protected virtual Task EnsureCanDeleteAsync(JsonObject entity, CancellationToken cancellationToken)
      => Task.CompletedTask;

    /// <summary>
    /// Define o valor apenas quando a propriedade não veio na requisição.
    /// </summary>
    protected static void SetWhenAbsent(JsonObject entity, string name, JsonNode? value)
    {
      ArgumentNullException.ThrowIfNull(entity);

      if (entity[name] is null)
      {
        entity[name] = value;
      }
    }

    /// <summary>
    /// Procura a declaração de um campo pelo nome, sem diferenciar maiúsculas de minúsculas.
    /// </summary>
    protected FieldDefinition? FindField(string name)
      => Fields.FirstOrDefault(
        candidate => string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Aplica em <paramref name="target"/> as propriedades presentes em <paramref name="source"/>,
    /// validadas e normalizadas, e devolve os campos alterados. As ausentes permanecem como estão,
    /// que é a semântica do PATCH.
    /// </summary>
    private HashSet<string> Apply(JsonObject source, JsonObject target)
    {
      var touched = new HashSet<string>(StringComparer.Ordinal);

      foreach (var property in source)
      {
        var field = FindField(property.Key)
          ?? throw new SquirrelValidationException(
            $"A propriedade '{property.Key}' não existe no card {Title}.");

        if (field.ReadOnly)
        {
          throw new SquirrelValidationException(
            $"A propriedade '{field.Name}' é preenchida pelo card {Title} e não pode ser enviada.");
        }

        // Grava sob o nome declarado no campo, e não sob o que veio na requisição, para que o
        // acervo guarde uma única grafia de cada propriedade.
        target[field.Name] = ReadValue(field, property.Value);

        touched.Add(field.Name);
      }

      return touched;
    }

    private JsonNode? ReadValue(FieldDefinition field, JsonNode? value)
    {
      // Null explícito limpa o campo; se ele for obrigatório, a checagem seguinte recusa.
      if (value is null || value.GetValueKind() == JsonValueKind.Null)
      {
        return null;
      }

      return field.Kind switch
      {
        FieldKind.Text => JsonValue.Create(ReadText(field, value)),
        FieldKind.Email => JsonValue.Create(ReadEmail(field, value)),
        FieldKind.Date => JsonValue.Create(ReadDate(field, value)),
        FieldKind.Reference => JsonValue.Create(ReadReference(field, value)),
        FieldKind.Integer => JsonValue.Create(ReadInteger(field, value)),
        FieldKind.Decimal => JsonValue.Create(ReadDecimal(field, value)),
        FieldKind.Boolean => JsonValue.Create(ReadBoolean(field, value)),
        _ => throw new SquirrelValidationException(
          $"O campo '{field.Name}' do card {Title} tem um tipo que a API não sabe tratar.")
      };
    }

    /// <summary>
    /// Lê um campo de texto, aplicando limite de tamanho e conjunto fechado de valores.
    /// </summary>
    protected virtual string ReadText(FieldDefinition field, JsonNode value)
    {
      ArgumentNullException.ThrowIfNull(field);

      var text = ReadString(field, value).Trim();

      if (text.Length == 0)
      {
        throw new SquirrelValidationException(
          $"'{field.Name}' não aceita texto vazio; envie null para deixar o campo sem valor.");
      }

      if (field.MaxLength is { } maxLength && text.Length > maxLength)
      {
        throw new SquirrelValidationException($"'{field.Name}' passa de {maxLength} caracteres.");
      }

      if (field.AllowedValues is { Count: > 0 } allowedValues)
      {
        // Normaliza para o valor declarado no schema, qualquer que seja a caixa recebida.
        return allowedValues.FirstOrDefault(
            allowed => string.Equals(allowed, text, StringComparison.OrdinalIgnoreCase))
          ?? throw new SquirrelValidationException(
            $"'{field.Name}' aceita apenas: {string.Join(", ", allowedValues)}.");
      }

      return text;
    }

    /// <summary>
    /// Lê um endereço de e-mail.
    /// </summary>
    protected virtual string ReadEmail(FieldDefinition field, JsonNode value)
    {
      ArgumentNullException.ThrowIfNull(field);

      var email = ReadText(field, value);

      if (!MailAddress.TryCreate(email, out _))
      {
        throw new SquirrelValidationException($"'{field.Name}' não é um endereço de e-mail válido.");
      }

      return email;
    }

    /// <summary>
    /// Lê uma data no formato <c>aaaa-MM-dd</c>. Sobrescreva para aceitar outro formato.
    /// </summary>
    protected virtual string ReadDate(FieldDefinition field, JsonNode value)
    {
      ArgumentNullException.ThrowIfNull(field);

      var text = ReadString(field, value).Trim();

      if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
      {
        throw new SquirrelValidationException($"'{field.Name}' precisa estar no formato aaaa-MM-dd.");
      }

      return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Lê o identificador apontado por um campo de referência. A existência do registro é
    /// verificada depois, na fase assíncrona, por <see cref="ReferenceExistsAsync"/>.
    /// </summary>
    private string ReadReference(FieldDefinition field, JsonNode value)
    {
      if (field.ReferencedCollection is null)
      {
        throw new InvalidOperationException(
          $"O campo '{field.Name}' do card {Title} é uma referência sem acervo declarado.");
      }

      return ReadString(field, value).Trim();
    }

    private long ReadInteger(FieldDefinition field, JsonNode value)
    {
      if (value.GetValueKind() != JsonValueKind.Number || !value.AsValue().TryGetValue<long>(out var number))
      {
        throw new SquirrelValidationException($"'{field.Name}' precisa ser um número inteiro.");
      }

      EnsureInRange(field, number);

      return number;
    }

    private double ReadDecimal(FieldDefinition field, JsonNode value)
    {
      if (value.GetValueKind() != JsonValueKind.Number || !value.AsValue().TryGetValue<double>(out var number))
      {
        throw new SquirrelValidationException($"'{field.Name}' precisa ser um número.");
      }

      EnsureInRange(field, number);

      return number;
    }

    private static bool ReadBoolean(FieldDefinition field, JsonNode value)
    {
      var kind = value.GetValueKind();

      if (kind != JsonValueKind.True && kind != JsonValueKind.False)
      {
        throw new SquirrelValidationException($"'{field.Name}' aceita apenas true ou false.");
      }

      return value.GetValue<bool>();
    }

    private static string ReadString(FieldDefinition field, JsonNode value)
      => value.GetValueKind() == JsonValueKind.String
        ? value.GetValue<string>()
        : throw new SquirrelValidationException($"'{field.Name}' precisa ser um texto.");

    private static void EnsureInRange(FieldDefinition field, double number)
    {
      if (field.Minimum is { } minimum && number < minimum)
      {
        throw new SquirrelValidationException($"'{field.Name}' não pode ser menor que {minimum}.");
      }

      if (field.Maximum is { } maximum && number > maximum)
      {
        throw new SquirrelValidationException($"'{field.Name}' não pode ser maior que {maximum}.");
      }
    }

    private void EnsureRequiredFilled(JsonObject entity)
    {
      foreach (var field in Fields)
      {
        // Indexador devolve null tanto para propriedade ausente quanto para null explícito,
        // e os dois casos deixam o campo obrigatório sem valor.
        if (field.Required && entity[field.Name] is null)
        {
          throw new SquirrelValidationException($"'{field.Name}' é obrigatório no card {Title}.");
        }
      }
    }

    /// <summary>
    /// Fase assíncrona da validação: confere contra o acervo as referências e os campos únicos
    /// de <paramref name="touched"/>, e por último chama <see cref="ValidateAsync"/>.
    /// </summary>
    /// <param name="entity">Registro já normalizado, como vai ficar gravado.</param>
    /// <param name="currentId">Identificador do registro alterado, ou <c>null</c> na criação.</param>
    /// <param name="touched">Campos a conferir, ou <c>null</c> para conferir todos.</param>
    /// <param name="cancellationToken">Cancelado no encerramento da requisição.</param>
    private async Task EnsureConstraintsAsync(
      JsonObject entity,
      string? currentId,
      IReadOnlyCollection<string>? touched,
      CancellationToken cancellationToken)
    {
      foreach (var field in Fields)
      {
        if (touched is not null && !touched.Contains(field.Name))
        {
          continue;
        }

        if (entity[field.Name] is not { } node)
        {
          continue;
        }

        var value = node.ToString();

        if (field.Kind == FieldKind.Reference
          && !await ReferenceExistsAsync(field.ReferencedCollection!, value, cancellationToken))
        {
          throw new SquirrelValidationException(
            $"'{field.Name}' aponta para o registro '{value}', que não existe em {field.ReferencedCollection}.");
        }

        if (field.Unique && await IsValueTakenAsync(field, value, currentId, cancellationToken))
        {
          throw new SquirrelConflictException(
            $"Já existe registro em {Title} com '{field.Name}' igual a '{value}'.");
        }
      }

      await ValidateAsync(entity, currentId, cancellationToken);
    }
  }
}
