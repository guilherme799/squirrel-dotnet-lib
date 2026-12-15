using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Squirrel.Lib.Orchestrator.Infra;
using Squirrel.Lib.Orchestrator.Services;

namespace Squirrel.Lib.Orchestrator
{
  public static class Extensions
  {
    /// <summary>
    /// Registra a orquestração. O tipo genérico é a tratativa das mensagens recebidas da fila,
    /// obrigatória: sem ela não há como resolver <see cref="IMessageHandler"/>.
    /// </summary>
    /// <typeparam name="TMessageHandler">
    /// Implementação de <see cref="IMessageHandler"/> do microserviço, registrada como scoped.
    /// </typeparam>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="configurePublisher">
    /// Configuração da fila. <see cref="PublisherOptions.QueueName"/> não tem padrão e precisa
    /// ser informado, caso contrário a inicialização do host falha.
    /// </param>
    /// <param name="cardAssemblies">
    /// Assemblies varridos em busca de cards e de modelos. Vazio varre apenas o assembly de
    /// entrada; informe os demais quando os tipos estiverem em outros projetos.
    /// </param>
    public static IServiceCollection AddOrchestrator<TMessageHandler>(
      this IServiceCollection services,
      Action<PublisherOptions> configurePublisher,
      params Assembly[] cardAssemblies)
      where TMessageHandler : class, IMessageHandler
    {
      ArgumentNullException.ThrowIfNull(configurePublisher);

      services
        .AddEndpointsApiExplorer()
        .AddSwaggerGen()
        // O filtro entra junto com o MVC para que a recusa declarada pelo modelo chegue ao
        // cliente como 400 ou 409: o CRUD do controller não captura exceção.
        .AddControllers(mvc => mvc.Filters.Add<SquirrelExceptionFilter>());

      services.Configure(configurePublisher);

      services.AddScoped<IMessageHandler, TMessageHandler>();

      Assembly[] assemblies = cardAssemblies.Length > 0
        ? cardAssemblies
        : Assembly.GetEntryAssembly() is { } entryAssembly ? [entryAssembly] : [];

      // Cards varridos uma vez aqui, e não a cada subida do host: o resultado é imutável
      // e fica disponível para qualquer serviço que queira listar o que o microserviço expõe.
      services.AddSingleton(SquirrelScanner.ScanCards(assemblies));

      foreach (var model in SquirrelScanner.ScanModels(assemblies))
      {
        // TryAdd para que um registro manual do dev, com factory ou outro lifetime,
        // continue valendo em vez de ser duplicado.
        services.TryAddScoped(model);
      }

      // Registrado duas vezes de propósito, apontando para a mesma instância: AddHostedService
      // sozinho só resolve IHostedService, e quem injeta PublisherHostedService para publicar
      // receberia um segundo objeto, sem canal aberto.
      services.AddSingleton<PublisherHostedService>();
      services.AddHostedService(sp => sp.GetRequiredService<PublisherHostedService>());

      return services;
    }

    public static WebApplication AddOrchestrator(this WebApplication app)
    {
      if (app.Environment.IsDevelopment())
      {
        app.UseSwagger();
        app.UseSwaggerUI();
      }

      app.UseHttpsRedirection();
      app.UseAuthorization();
      app.MapControllers();

      return app;
    }
  }
}
