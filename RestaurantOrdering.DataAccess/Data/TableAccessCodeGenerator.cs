using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;

namespace RestaurantOrdering.DataAccess.Data;

public static class TableAccessCodeGenerator
{
    public static async Task<string> GenerateAsync(ApplicationDbContext context)
    {
        const string allowed = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        string code;

        do
        {
            code = RandomNumberGenerator.GetString(allowed, 10);
        }
        while (await context.RestaurantTables.AnyAsync(table => table.AccessCode == code));

        return code;
    }
}
