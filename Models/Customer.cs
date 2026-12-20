using System.ComponentModel.DataAnnotations;

namespace SariSariStore.Models;

/// <summary>
/// A customer on the utang list. BalanceCentavos is positive when they owe the store.
/// </summary>
public class Customer
{
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; } = "";

    [StringLength(30)]
    public string? Phone { get; set; }

    [StringLength(200)]
    public string? Note { get; set; }

    public long BalanceCentavos { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public List<CreditEntry> Entries { get; set; } = new();
}
