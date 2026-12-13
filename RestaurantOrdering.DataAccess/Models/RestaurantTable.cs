using System.Collections.Generic;

namespace RestaurantOrdering.DataAccess.Models;

public class RestaurantTable
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string AccessCode { get; set; } = string.Empty;

    public ICollection<TableSession> Sessions { get; set; } = new List<TableSession>();
}