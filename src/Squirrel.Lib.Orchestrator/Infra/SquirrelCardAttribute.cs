using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Squirrel.Lib.Orchestrator.Infra
{
  [AttributeUsage(AttributeTargets.Class)]
  public class SquirrelCardAttribute : Attribute
  {
    public string Title { get; }

    public string Description { get; }

    public Uri BaseUrl { get; }

    /// <summary>
    /// Declara o card da classe.
    /// </summary>
    /// <param name="title">Título do card.</param>
    /// <param name="description">Descrição do card.</param>
    /// <param name="baseUrl">
    /// URL base absoluta, recebida como string porque argumento de atributo aceita apenas
    /// constante de tempo de compilação: com o parâmetro tipado como <see cref="Uri"/>,
    /// qualquer uso do atributo falha com CS0181.
    /// </param>
    public SquirrelCardAttribute(string title, string description, string baseUrl)
    {
      Title = title;
      Description = description;
      BaseUrl = new Uri(baseUrl, UriKind.Absolute);
    }
  }
}
