namespace Squirrel.Lib.Orchestrator.Infra
{
  /// <summary>
  /// Payload recusado pelo card: propriedade desconhecida, tipo errado, campo obrigatório
  /// ausente ou valor fora do que o schema declara.
  /// </summary>
  /// <remarks>
  /// Lançada pelo <see cref="SquirrelModel"/> do microserviço e convertida em
  /// <c>400 Bad Request</c> pelo <see cref="SquirrelExceptionFilter"/>.
  /// </remarks>
  public class SquirrelValidationException : Exception
  {
    public SquirrelValidationException(string message) : base(message)
    {
    }

    public SquirrelValidationException(string message, Exception innerException)
      : base(message, innerException)
    {
    }
  }

  /// <summary>
  /// Operação recusada por colidir com o estado atual do card: valor único repetido ou registro
  /// ainda referenciado por outro card.
  /// </summary>
  /// <remarks>
  /// Lançada pelo <see cref="SquirrelModel"/> do microserviço e convertida em
  /// <c>409 Conflict</c> pelo <see cref="SquirrelExceptionFilter"/>.
  /// </remarks>
  public class SquirrelConflictException : Exception
  {
    public SquirrelConflictException(string message) : base(message)
    {
    }

    public SquirrelConflictException(string message, Exception innerException)
      : base(message, innerException)
    {
    }
  }
}
