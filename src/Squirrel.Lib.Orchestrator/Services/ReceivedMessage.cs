namespace Squirrel.Lib.Orchestrator.Services
{
  /// <summary>
  /// Mensagem entregue pela fila, já decodificada como texto UTF-8.
  /// </summary>
  /// <param name="Body">Conteúdo da mensagem.</param>
  /// <param name="RoutingKey">Routing key com que a mensagem chegou na fila.</param>
  /// <param name="MessageId">Identificador definido pelo publicador, quando informado.</param>
  public sealed record ReceivedMessage(string Body, string RoutingKey, string? MessageId);
}
