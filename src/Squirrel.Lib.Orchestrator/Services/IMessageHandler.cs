namespace Squirrel.Lib.Orchestrator.Services
{
  /// <summary>
  /// Tratativa das mensagens recebidas da fila. Cada microserviço fornece a própria
  /// implementação ao registrar a biblioteca.
  /// </summary>
  public interface IMessageHandler
  {
    /// <summary>
    /// Trata uma mensagem entregue pela fila.
    /// </summary>
    /// <remarks>
    /// Retorno normal confirma a mensagem no broker (ack). Exceção rejeita a mensagem
    /// (nack), com ou sem devolução para a fila conforme <see cref="PublisherOptions.RequeueOnFailure"/>.
    /// </remarks>
    /// <param name="message">Mensagem recebida, já decodificada como texto UTF-8.</param>
    /// <param name="cancellationToken">Cancelado no encerramento do host ou da entrega.</param>
    Task HandleAsync(ReceivedMessage message, CancellationToken cancellationToken);
  }
}
