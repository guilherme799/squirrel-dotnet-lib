using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Squirrel.Lib.Orchestrator.Infra
{
  /// <summary>
  /// CRUD de um card sobre o <typeparamref name="TModel"/> correspondente.
  /// </summary>
  /// <remarks>
  /// Abstrata de propósito: o MVC não descobre controller genérico aberto, então o
  /// microserviço precisa derivar um tipo fechado, e é o nome dele que o token
  /// <c>[controller]</c> usa na rota.
  /// </remarks>
  /// <example>
  /// <code>
  /// [SquirrelCard("Pedidos", "Gestão de pedidos", "https://pedidos.local/api")]
  /// public class PedidosController : SquirrelController&lt;PedidosModel&gt;
  /// {
  ///   public PedidosController(PedidosModel model) : base(model) { }
  /// }
  /// </code>
  /// </example>
  [ApiController]
  [Route("[controller]")]
  [Produces("application/json")]
  public abstract class SquirrelController<TModel> : ControllerBase
    where TModel : SquirrelModel
  {
    protected SquirrelController(TModel model)
    {
      ArgumentNullException.ThrowIfNull(model);

      Model = model;
    }

    /// <summary>
    /// Fonte de dados do card.
    /// </summary>
    protected TModel Model { get; }

    /// <summary>
    /// Propriedade do JSON que carrega o identificador do registro, usada para montar o
    /// cabeçalho <c>Location</c> do 201. Sobrescreva quando o card não usar <c>id</c>.
    /// </summary>
    protected virtual string IdPropertyName => "id";

    /// <summary>
    /// Lista todos os registros do card.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<JsonObject>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<JsonObject>>> GetAll(CancellationToken cancellationToken)
    {
      return Ok(await Model.GetAllAsync(cancellationToken));
    }

    /// <summary>
    /// Schema do card.
    /// </summary>
    /// <remarks>
    /// Declarado antes de <see cref="GetOne"/> só por leitura: o roteamento por atributo
    /// resolve segmento literal na frente de parâmetro, então <c>/schema</c> nunca cai
    /// no <c>{id}</c>, independente da ordem.
    /// </remarks>
    [HttpGet("schema")]
    [ProducesResponseType(typeof(JsonObject), StatusCodes.Status200OK)]
    public async Task<ActionResult<JsonObject>> GetSchema(CancellationToken cancellationToken)
    {
      return Ok(await Model.GetSchemaAsync(cancellationToken));
    }

    /// <summary>
    /// Busca um registro pelo identificador.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(JsonObject), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JsonObject>> GetOne(string id, CancellationToken cancellationToken)
    {
      var entity = await Model.GetOneAsync(id, cancellationToken);

      if (entity is null)
      {
        return NotFound();
      }

      return Ok(entity);
    }

    /// <summary>
    /// Cria um registro.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(JsonObject), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<JsonObject>> Post(
      [FromBody] JsonObject entity,
      CancellationToken cancellationToken)
    {
      var created = await Model.AddAsync(entity, cancellationToken);

      var id = created[IdPropertyName]?.ToString();

      if (id is null)
      {
        // Sem identificador no corpo não há rota para apontar no Location.
        return StatusCode(StatusCodes.Status201Created, created);
      }

      return CreatedAtAction(nameof(GetOne), new { id }, created);
    }

    /// <summary>
    /// Altera parcialmente um registro: só as propriedades enviadas são aplicadas.
    /// </summary>
    [HttpPatch("{id}")]
    [ProducesResponseType(typeof(JsonObject), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JsonObject>> Patch(
      string id,
      [FromBody] JsonObject changes,
      CancellationToken cancellationToken)
    {
      var updated = await Model.UpdateAsync(id, changes, cancellationToken);

      if (updated is null)
      {
        return NotFound();
      }

      return Ok(updated);
    }

    /// <summary>
    /// Remove um registro.
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
      var deleted = await Model.DeleteAsync(id, cancellationToken);

      if (deleted is null)
      {
        return NotFound();
      }

      return NoContent();
    }
  }
}
