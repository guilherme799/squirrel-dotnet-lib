namespace Squirrel.Lib.Orchestrator.Infra
{
  /// <summary>
  /// Card descoberto em uma classe decorada com <see cref="SquirrelCardAttribute"/>,
  /// no formato publicado na fila.
  /// </summary>
  /// <param name="TypeName">Nome completo da classe decorada.</param>
  /// <param name="Title">Título informado no atributo.</param>
  /// <param name="Description">Descrição informada no atributo.</param>
  /// <param name="BaseUrl">URL base informada no atributo.</param>
  public sealed record SquirrelCard(string TypeName, string Title, string Description, Uri BaseUrl);
}
