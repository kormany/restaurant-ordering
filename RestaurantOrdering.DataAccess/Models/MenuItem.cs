namespace RestaurantOrdering.DataAccess.Models;

public class MenuItem
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public bool IsAvailable { get; set; } = true;

    public int MenuCategoryId { get; set; }

    public MenuCategory MenuCategory { get; set; } = null!;

    public int Version { get; set; }

    public int Allergens { get; set; }

    public int Tags { get; set; }

    public bool IsDeleted { get; set; }
}