using Squirrel.Lib.Orchestrator.Infra;

namespace Squirrel.Lib.Orchestrator.Services
{
  /// <summary>
  /// Configuração de conexão e consumo da fila usada pelo <see cref="PublisherHostedService"/>.
  /// </summary>
  public class PublisherOptions
  {
    /// <summary>
    /// URI AMQP do broker, no formato <c>amqp://usuario:senha@host:porta/vhost</c>.
    /// </summary>
    public string ConnectionUri { get; set; } = "amqp://guest:guest@localhost:5672";

    /// <summary>
    /// Nome da fila declarada na inicialização, usada tanto para publicar quanto para consumir.
    /// Obrigatório.
    /// </summary>
    public string QueueName { get; set; } = string.Empty;

    /// <summary>
    /// Nome exibido na aba Connections do painel do RabbitMQ. Facilita identificar
    /// qual microserviço abriu a conexão.
    /// </summary>
    public string? ClientName { get; set; }

    /// <summary>
    /// Quantidade de mensagens entregues ao consumidor antes do primeiro ack.
    /// Com 1, o broker só envia a próxima depois que a atual é confirmada.
    /// </summary>
    public ushort PrefetchCount { get; set; } = 1;

    /// <summary>
    /// Fila que recebe, na inicialização, o JSON com os cards das classes decoradas
    /// com <see cref="SquirrelCardAttribute"/>.
    /// </summary>
    /// <remarks>
    /// Propositalmente diferente de <see cref="QueueName"/>: o serviço consome a própria
    /// <see cref="QueueName"/>, então publicar os cards nela faria o serviço receber de
    /// volta o próprio anúncio.
    /// </remarks>
    public string CardsQueueName { get; set; } = "squirrel.cards";

    /// <summary>
    /// Quando o tratamento da mensagem falha, devolve a mensagem para a fila.
    /// O padrão é <c>false</c> porque requeue em mensagem que falha sempre
    /// produz um laço infinito de reentrega; com <c>false</c> a mensagem vai
    /// para a dead letter exchange da fila, quando houver.
    /// </summary>
    public bool RequeueOnFailure { get; set; }

    /// <summary>
    /// Quando verdadeiro, broker inalcançável na inicialização derruba o host.
    /// </summary>
    /// <remarks>
    /// O padrão é <c>false</c>: o host sobe, os endpoints HTTP respondem e a conexão é tentada
    /// em segundo plano a cada <see cref="BrokerRetryDelay"/>. Sem isso, broker reiniciando,
    /// oscilação de rede ou ordem de subida em deploy derrubam um microserviço cujo lado HTTP
    /// está íntegro. Ligue em ambiente onde subir sem fila é pior do que não subir.
    /// <para>
    /// Vale só para a indisponibilidade do broker. Erro de configuração continua derrubando o
    /// host em qualquer caso: <see cref="QueueName"/> em branco, <see cref="ConnectionUri"/> fora
    /// do formato ou credencial recusada.
    /// </para>
    /// </remarks>
    public bool RequireBrokerOnStartup { get; set; }

    /// <summary>
    /// Intervalo entre as tentativas de conexão enquanto o broker não responde.
    /// </summary>
    /// <remarks>
    /// Vale apenas para a primeira conexão. Depois dela, a recuperação automática do próprio
    /// cliente RabbitMQ cuida das quedas, restabelecendo topologia e consumidores.
    /// </remarks>
    public TimeSpan BrokerRetryDelay { get; set; } = TimeSpan.FromSeconds(10);
  }
}
