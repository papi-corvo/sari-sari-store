using System.ComponentModel.DataAnnotations;

namespace SariSariStore.Models;

public class Category
{
    public int Id { get; set; }

    [Required, StringLength(60)]
    public string Name { get; set; } = "";

    public int SortOrder { get; set; }

    public List<Product> Products { get; set; } = new();
}
