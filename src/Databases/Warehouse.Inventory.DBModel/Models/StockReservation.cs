using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Warehouse.Common.Interfaces;

namespace Warehouse.Inventory.DBModel.Models;

/// <summary>
/// Represents the quantity one stock level holds for a pick list line of a sales order.
/// <para>See <see cref="StockLevel"/>.</para>
/// </summary>
[Table("StockReservations", Schema = "inventory")]
public sealed class StockReservation : IEntity
{
    /// <summary>
    /// Gets or sets the auto-incrementing primary key.
    /// </summary>
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the foreign key to the stock level that holds the quantity.
    /// </summary>
    [ForeignKey(nameof(StockLevel))]
    public int StockLevelId { get; set; }

    /// <summary>
    /// Gets or sets the ID of the sales order in the fulfillment schema.
    /// </summary>
    [Required]
    public int SalesOrderId { get; set; }

    /// <summary>
    /// Gets or sets the ID of the pick list line in the fulfillment schema.
    /// </summary>
    [Required]
    public int PickListLineId { get; set; }

    /// <summary>
    /// Gets or sets the quantity the stock level still holds.
    /// </summary>
    [Required]
    [Column(TypeName = "decimal(18,4)")]
    public decimal Quantity { get; set; }

    /// <summary>
    /// Gets or sets the UTC creation timestamp.
    /// </summary>
    [Required]
    [Column(TypeName = "datetime2(7)")]
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the UTC timestamp when the pick list line was released or its order shipped.
    /// </summary>
    [Column(TypeName = "datetime2(7)")]
    public DateTime? ReleasedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the navigation property to the stock level.
    /// </summary>
    public StockLevel StockLevel { get; set; } = null!;
}
