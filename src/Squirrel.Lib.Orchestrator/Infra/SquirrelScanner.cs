using System.Reflection;

namespace Squirrel.Lib.Orchestrator.Infra
{
  /// <summary>
  /// Varre assemblies em busca dos dois lados de um card: a declaração
  /// (<see cref="SquirrelCardAttribute"/>) e a fonte de dados (<see cref="SquirrelModel"/>).
  /// </summary>
  public static class SquirrelScanner
  {
    /// <summary>
    /// Retorna um card para cada classe decorada com <see cref="SquirrelCardAttribute"/>.
    /// </summary>
    public static IReadOnlyList<SquirrelCard> ScanCards(IEnumerable<Assembly> assemblies)
    {
      ArgumentNullException.ThrowIfNull(assemblies);

      var cards = new List<SquirrelCard>();

      foreach (var type in GetTypes(assemblies))
      {
        // inherit: false porque AttributeUsage não desliga herança de atributo. Sem isso,
        // cada subclasse de uma classe decorada devolveria um card repetido, com o mesmo
        // Title e BaseUrl da base.
        var attribute = type.GetCustomAttribute<SquirrelCardAttribute>(inherit: false);

        if (attribute is null)
        {
          continue;
        }

        cards.Add(new SquirrelCard(
          type.FullName ?? type.Name,
          attribute.Title,
          attribute.Description,
          attribute.BaseUrl));
      }

      return cards;
    }

    /// <summary>
    /// Retorna os tipos concretos derivados de <see cref="SquirrelModel"/>, para registro no DI.
    /// </summary>
    public static IReadOnlyList<Type> ScanModels(IEnumerable<Assembly> assemblies)
    {
      ArgumentNullException.ThrowIfNull(assemblies);

      var models = new List<Type>();

      foreach (var type in GetTypes(assemblies))
      {
        // Abstrato não instancia e genérico aberto o DI não sabe fechar.
        if (type.IsAbstract || type.IsGenericTypeDefinition || !type.IsSubclassOf(typeof(SquirrelModel)))
        {
          continue;
        }

        models.Add(type);
      }

      return models;
    }

    private static IEnumerable<Type> GetTypes(IEnumerable<Assembly> assemblies)
    {
      foreach (var assembly in assemblies.Distinct())
      {
        IEnumerable<Type> types;

        try
        {
          types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
          // Uma dependência ausente derruba o GetTypes inteiro; os tipos que carregaram
          // continuam acessíveis pela exceção e ainda rendem cards e modelos válidos.
          types = ex.Types.OfType<Type>();
        }

        foreach (var type in types)
        {
          yield return type;
        }
      }
    }
  }
}
