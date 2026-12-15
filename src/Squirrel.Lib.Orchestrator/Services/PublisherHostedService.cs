using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;
using Squirrel.Lib.Orchestrator.Infra;

namespace Squirrel.Lib.Orchestrator.Services
{
  public class PublisherHostedService : IHostedService, IAsyncDisposable
  {
    private static readonly JsonSerializerOptions CardSerializerOptions = new()
    {
      PropertyNamingPolicy = JsonNamingPolicy.CamelCase,

      // O encoder padrão escaparia acento para \uXXXX. A mensagem não vai para HTML,
      // então o relaxado mantém o payload legível no painel do broker.
      Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly PublisherOptions _options;
    private readonly IReadOnlyList<SquirrelCard> _cards;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PublisherHostedService> _logger;
    private readonly CancellationTokenSource _stopping = new();

    private IConnection? _connection;
    private IChannel? _channel;
    private Task? _retrying;

    public PublisherHostedService(
      IOptions<PublisherOptions> options,
      IReadOnlyList<SquirrelCard> cards,
      IServiceScopeFactory scopeFactory,
      ILogger<PublisherHostedService> logger)
    {
      _options = options.Value;
      _cards = cards;
      _scopeFactory = scopeFactory;
      _logger = logger;
    }

    /// <summary>
    /// Indica se há canal aberto com o broker. Falso enquanto a primeira conexão não acontece,
    /// quando <see cref="PublisherOptions.RequireBrokerOnStartup"/> está desligado.
    /// </summary>
    /// <remarks>
    /// Exposto para o microserviço publicar o estado em um health check: com o host subindo sem
    /// broker, o log é o único outro lugar onde a indisponibilidade aparece.
    /// </remarks>
    public bool IsConnected => _channel is { IsOpen: true };

    public async Task StartAsync(CancellationToken cancellationToken)
    {
      ArgumentException.ThrowIfNullOrWhiteSpace(_options.QueueName, nameof(_options.QueueName));
      ArgumentException.ThrowIfNullOrWhiteSpace(_options.CardsQueueName, nameof(_options.CardsQueueName));

      // Fora do try: URI malformada é erro de configuração, e tentar de novo a cada dez segundos
      // não conserta string errada.
      var endpoint = new Uri(_options.ConnectionUri);

      try
      {
        await ConnectAsync(endpoint, cancellationToken);
      }
      catch (BrokerUnreachableException ex) when (!_options.RequireBrokerOnStartup)
      {
        _logger.LogWarning(
          ex,
          "Broker inalcançável em {Host}:{Port}. O host sobe assim mesmo e a conexão será tentada a cada {Delay}; até lá o serviço não consome nem publica.",
          endpoint.Host,
          endpoint.Port,
          _options.BrokerRetryDelay);

        // Sem await: o host precisa seguir subindo. A referência fica guardada para o StopAsync
        // encerrar o laço em vez de deixar tarefa solta depois do shutdown.
        _retrying = RetryUntilConnectedAsync(endpoint);
      }
    }

    /// <summary>
    /// Abre a conexão, declara as filas, começa a consumir e anuncia os cards.
    /// </summary>
    private async Task ConnectAsync(Uri endpoint, CancellationToken cancellationToken)
    {
      var factory = new ConnectionFactory
      {
        Uri = endpoint,
        ClientProvidedName = _options.ClientName
      };

      IConnection? connection = null;
      IChannel? channel = null;

      try
      {
        connection = await factory.CreateConnectionAsync(cancellationToken);
        channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
          queue: _options.QueueName,
          durable: true,
          exclusive: false,
          autoDelete: false,
          arguments: null,
          cancellationToken: cancellationToken);

        if (_options.CardsQueueName == _options.QueueName)
        {
          _logger.LogWarning(
            "CardsQueueName e QueueName apontam para {Queue}: o serviço vai consumir o próprio anúncio de cards.",
            _options.QueueName);
        }
        else
        {
          await channel.QueueDeclareAsync(
            queue: _options.CardsQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);
        }

        await channel.BasicQosAsync(
          prefetchSize: 0,
          prefetchCount: _options.PrefetchCount,
          global: false,
          cancellationToken: cancellationToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += HandleDeliveryAsync;

        await channel.BasicConsumeAsync(
          queue: _options.QueueName,
          autoAck: false,
          consumer: consumer,
          cancellationToken: cancellationToken);
      }
      catch
      {
        // Descarta o que ficou pela metade: sem isso, cada tentativa frustrada deixaria um
        // socket aberto para trás.
        if (channel is not null)
        {
          await channel.DisposeAsync();
        }

        if (connection is not null)
        {
          await connection.DisposeAsync();
        }

        throw;
      }

      // Publicados só agora, com tudo pronto: PublishAsync enxerga o canal por estes campos e
      // não pode alcançar um meio configurado.
      _connection = connection;
      _channel = channel;

      _logger.LogInformation("Consumindo a fila {Queue}.", _options.QueueName);

      await PublishCardsAsync(cancellationToken);
    }

    /// <summary>
    /// Tenta conectar até conseguir ou até o host encerrar.
    /// </summary>
    /// <remarks>
    /// Só cobre a primeira conexão: uma vez conectado, a recuperação automática do cliente
    /// RabbitMQ assume as quedas seguintes.
    /// </remarks>
    private async Task RetryUntilConnectedAsync(Uri endpoint)
    {
      var token = _stopping.Token;
      var attempt = 0;

      while (!token.IsCancellationRequested)
      {
        try
        {
          await Task.Delay(_options.BrokerRetryDelay, token);

          attempt++;

          await ConnectAsync(endpoint, token);

          _logger.LogInformation(
            "Conexão com o broker estabelecida na tentativa {Attempt}.",
            attempt);

          return;
        }
        catch (OperationCanceledException)
        {
          return;
        }
        catch (Exception ex)
        {
          // Debug, e não Warning: o aviso da inicialização já contou o que houve, e uma linha a
          // cada tentativa encheria o log. O estado corrente fica em IsConnected.
          _logger.LogDebug(
            ex,
            "Tentativa {Attempt} de conectar em {Host}:{Port} falhou.",
            attempt,
            endpoint.Host,
            endpoint.Port);
        }
      }
    }

    /// <summary>
    /// Publica, como um único JSON, os cards descobertos no registro da orquestração.
    /// </summary>
    private async Task PublishCardsAsync(CancellationToken cancellationToken)
    {
      if (_cards.Count == 0)
      {
        _logger.LogWarning(
          "Nenhuma classe decorada com {Attribute} foi encontrada; nada publicado em {Queue}.",
          nameof(SquirrelCardAttribute),
          _options.CardsQueueName);

        return;
      }

      var json = JsonSerializer.SerializeToUtf8Bytes(_cards, CardSerializerOptions);

      await PublishToQueueAsync(_options.CardsQueueName, json, "application/json", cancellationToken);

      _logger.LogInformation(
        "{Count} card(s) publicados na fila {Queue}.",
        _cards.Count,
        _options.CardsQueueName);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
      await _stopping.CancelAsync();

      if (_retrying is { } retrying)
      {
        // O laço observa o mesmo token e encerra sozinho; aguardar evita fechar a conexão
        // embaixo de uma tentativa em curso.
        await retrying;
      }

      if (_channel is not null)
      {
        await _channel.CloseAsync(cancellationToken);
      }

      if (_connection is not null)
      {
        await _connection.CloseAsync(cancellationToken);
      }
    }

    /// <summary>
    /// Publica uma mensagem de texto na fila configurada.
    /// </summary>
    public Task PublishAsync(string message, CancellationToken cancellationToken = default)
      => PublishAsync(Encoding.UTF8.GetBytes(message), "text/plain", cancellationToken);

    /// <summary>
    /// Publica uma mensagem na fila configurada.
    /// </summary>
    public Task PublishAsync(
      ReadOnlyMemory<byte> body,
      string contentType,
      CancellationToken cancellationToken = default)
      => PublishToQueueAsync(_options.QueueName, body, contentType, cancellationToken);

    private async Task PublishToQueueAsync(
      string queue,
      ReadOnlyMemory<byte> body,
      string contentType,
      CancellationToken cancellationToken)
    {
      if (_channel is null)
      {
        throw new InvalidOperationException(
          $"Não há canal aberto para publicar: o broker segue inalcançável desde a inicialização. "
          + $"Consulte {nameof(IsConnected)} antes de publicar, ou ligue "
          + $"{nameof(PublisherOptions)}.{nameof(PublisherOptions.RequireBrokerOnStartup)} para o host "
          + $"não subir sem fila.");
      }

      var properties = new BasicProperties
      {
        // Sem isso a mensagem vive apenas na memória do broker e some em um restart.
        Persistent = true,
        ContentType = contentType,
        MessageId = Guid.NewGuid().ToString(),
        Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds())
      };

      await _channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: queue,
        mandatory: true,
        basicProperties: properties,
        body: body,
        cancellationToken: cancellationToken);
    }

    private async Task HandleDeliveryAsync(object sender, BasicDeliverEventArgs delivery)
    {
      var channel = _channel;

      if (channel is null)
      {
        return;
      }

      // O token do delivery morre com a entrega; o do serviço sinaliza o shutdown do host.
      using var linked = CancellationTokenSource.CreateLinkedTokenSource(
        delivery.CancellationToken,
        _stopping.Token);

      var message = new ReceivedMessage(
        Encoding.UTF8.GetString(delivery.Body.Span),
        delivery.RoutingKey,
        delivery.BasicProperties.MessageId);

      try
      {
        // Um escopo por mensagem: o hosted service é singleton, e sem isso o handler
        // não poderia depender de serviços scoped (DbContext, repositórios, etc.).
        await using var scope = _scopeFactory.CreateAsyncScope();

        var handler = scope.ServiceProvider.GetRequiredService<IMessageHandler>();

        await handler.HandleAsync(message, linked.Token);

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, linked.Token);
      }
      catch (Exception ex)
      {
        _logger.LogError(
          ex,
          "Falha ao tratar a mensagem {MessageId} da fila {Queue}.",
          message.MessageId,
          _options.QueueName);

        await channel.BasicNackAsync(
          delivery.DeliveryTag,
          multiple: false,
          requeue: _options.RequeueOnFailure,
          CancellationToken.None);
      }
    }

    public async ValueTask DisposeAsync()
    {
      _stopping.Dispose();

      if (_channel is not null)
      {
        await _channel.DisposeAsync();
      }

      if (_connection is not null)
      {
        await _connection.DisposeAsync();
      }

      GC.SuppressFinalize(this);
    }
  }
}
