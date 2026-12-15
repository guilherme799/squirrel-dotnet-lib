using System.Text.Json.Nodes;

namespace Squirrel.Lib.Orchestrator.Infra
{
  /// <summary>
  /// Traduz a lista de <see cref="FieldDefinition"/> de um card para JSON Schema.
  /// </summary>
  public static class CardSchema
  {
    public static JsonObject Build(
      string title,
      string description,
      IReadOnlyList<FieldDefinition> fields)
    {
      ArgumentNullException.ThrowIfNull(fields);

      var properties = new JsonObject();
      var required = new JsonArray();

      foreach (var field in fields)
      {
        properties[field.Name] = Describe(field);

        if (field.Required)
        {
          required.Add(field.Name);
        }
      }

      var schema = new JsonObject
      {
        ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
        ["title"] = title,
        ["description"] = description,
        ["type"] = "object",

        // Espelha a validação do modelo, que recusa propriedade fora da lista de campos.
        ["additionalProperties"] = false,
        ["properties"] = properties
      };

      if (required.Count > 0)
      {
        schema["required"] = required;
      }

      return schema;
    }

    private static JsonObject Describe(FieldDefinition field)
    {
      var property = new JsonObject
      {
        ["type"] = JsonTypeOf(field.Kind),
        ["description"] = field.Description
      };

      if (field.Kind == FieldKind.Email)
      {
        property["format"] = "email";
      }

      if (field.Kind == FieldKind.Date)
      {
        property["format"] = "date";
      }

      if (field.ReadOnly)
      {
        property["readOnly"] = true;
      }

      if (field.MaxLength is { } maxLength)
      {
        property["maxLength"] = maxLength;
      }

      if (field.Minimum is { } minimum)
      {
        property["minimum"] = minimum;
      }

      if (field.Maximum is { } maximum)
      {
        property["maximum"] = maximum;
      }

      if (field.AllowedValues is { Count: > 0 } allowedValues)
      {
        var values = new JsonArray();

        foreach (var value in allowedValues)
        {
          values.Add(value);
        }

        property["enum"] = values;
      }

      if (field.ReferencedCollection is { } referencedCollection)
      {
        // Extensão fora do vocabulário do JSON Schema, prefixada com x- por convenção:
        // diz ao consumidor em qual card buscar os valores válidos do campo.
        property["x-references"] = referencedCollection;
      }

      return property;
    }

    private static string JsonTypeOf(FieldKind kind) => kind switch
    {
      FieldKind.Integer => "integer",
      FieldKind.Decimal => "number",
      FieldKind.Boolean => "boolean",
      _ => "string"
    };
  }
}
