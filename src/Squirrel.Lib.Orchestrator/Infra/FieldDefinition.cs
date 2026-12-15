namespace Squirrel.Lib.Orchestrator.Infra
{
  /// <summary>
  /// Natureza do valor aceito em um campo do card.
  /// </summary>
  public enum FieldKind
  {
    /// <summary>Texto livre.</summary>
    Text,

    /// <summary>Texto validado como endereço de e-mail.</summary>
    Email,

    /// <summary>Número inteiro.</summary>
    Integer,

    /// <summary>Número com casas decimais.</summary>
    Decimal,

    /// <summary>Verdadeiro ou falso.</summary>
    Boolean,

    /// <summary>Data no formato <c>aaaa-MM-dd</c>.</summary>
    Date,

    /// <summary>Identificador de um registro de outro card.</summary>
    Reference
  }

  /// <summary>
  /// Declaração de um campo do card.
  /// </summary>
  /// <remarks>
  /// A mesma lista alimenta o schema devolvido em <c>GET /{card}/schema</c> e a validação do
  /// corpo das requisições feita pelo <see cref="SquirrelFieldModel"/>. Fossem duas descrições
  /// separadas, o schema publicado e o que a API realmente aceita divergiriam na primeira
  /// alteração de campo.
  /// </remarks>
  public sealed class FieldDefinition
  {
    /// <summary>Nome da propriedade no JSON, em camelCase.</summary>
    public required string Name { get; init; }

    /// <summary>Natureza do valor aceito.</summary>
    public required FieldKind Kind { get; init; }

    /// <summary>Descrição exibida no schema.</summary>
    public required string Description { get; init; }

    /// <summary>Quando verdadeiro, o registro não pode ficar sem valor nesse campo.</summary>
    public bool Required { get; init; }

    /// <summary>Quando verdadeiro, o campo é preenchido pelo card e recusado no corpo da requisição.</summary>
    public bool ReadOnly { get; init; }

    /// <summary>Quando verdadeiro, o valor não pode se repetir entre os registros do card.</summary>
    public bool Unique { get; init; }

    /// <summary>Limite de caracteres, para os campos de texto.</summary>
    public int? MaxLength { get; init; }

    /// <summary>Menor valor aceito, para os campos numéricos.</summary>
    public double? Minimum { get; init; }

    /// <summary>Maior valor aceito, para os campos numéricos.</summary>
    public double? Maximum { get; init; }

    /// <summary>Conjunto fechado de valores aceitos, para os campos de texto.</summary>
    public IReadOnlyList<string>? AllowedValues { get; init; }

    /// <summary>
    /// Conjunto de registros apontado por um campo <see cref="FieldKind.Reference"/>, resolvido
    /// pela camada de armazenamento do modelo.
    /// </summary>
    public string? ReferencedCollection { get; init; }
  }
}
