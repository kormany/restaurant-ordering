using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantOrdering.DataAccess.Models;

namespace RestaurantOrdering.DataAccess.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        // Staff role
        const string staffRole = "Staff";

        if (!await roleManager.RoleExistsAsync(staffRole))
        {
            var roleResult = await roleManager.CreateAsync(
                new IdentityRole(staffRole));

            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    string.Join(", ", roleResult.Errors.Select(e => e.Description)));
            }
        }

        // Staff accounts
        var staffAccounts = new[]
        {
            new
            {
                Email = "staff1@restaurant.local",
                FullName = "Restaurant Administrator"
            },
            new
            {
                Email = "staff2@restaurant.local",
                FullName = "Restaurant Employee"
            }
        };

        foreach (var account in staffAccounts)
        {
            var user = await userManager.FindByEmailAsync(account.Email);

            if (user == null)
            {
                user = new ApplicationUser
                {
                    UserName = account.Email,
                    Email = account.Email,
                    EmailConfirmed = true,
                    FullName = account.FullName
                };

                var result = await userManager.CreateAsync(
                    user,
                    "Restaurant123!");

                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }

            if (!await userManager.IsInRoleAsync(user, staffRole))
            {
                var result = await userManager.AddToRoleAsync(user, staffRole);
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }
        }

        // Menu categories
        var categories = new[]
        {
            new MenuCategory { Name = "Előételek", DisplayOrder = 1 },
            new MenuCategory { Name = "Levesek", DisplayOrder = 2 },
            new MenuCategory { Name = "Főételek", DisplayOrder = 3 },
            new MenuCategory { Name = "Desszertek", DisplayOrder = 4 },
            new MenuCategory { Name = "Italok", DisplayOrder = 5 }
        };

        foreach (var category in categories)
        {
            if (!await context.MenuCategories.AnyAsync(
                x => x.Name == category.Name))
            {
                context.MenuCategories.Add(category);
            }
        }

        await context.SaveChangesAsync();

        var categoryIds = await context.MenuCategories
            .ToDictionaryAsync(x => x.Name, x => x.Id);

        // Menu items
        var menuItems = new[]
        {
            new MenuItem
            {
                Name = "Görög saláta",
                Description = "Friss zöldségek feta sajttal és olívabogyóval.",
                Price = 2490m,
                MenuCategoryId = categoryIds["Előételek"]
            },
            new MenuItem
            {
                Name = "Húsleves",
                Description = "Hagyományos húsleves zöldségekkel és tésztával.",
                Price = 1790m,
                MenuCategoryId = categoryIds["Levesek"]
            },
            new MenuItem
            {
                Name = "Rántott csirkemell",
                Description = "Rántott csirkemell hasábburgonyával.",
                Price = 3290m,
                MenuCategoryId = categoryIds["Főételek"]
            },
            new MenuItem
            {
                Name = "Somlói galuska (fél adag)",
                Description = "Hagyományos somlói galuska fél adagban.",
                Price = 1290m,
                MenuCategoryId = categoryIds["Desszertek"]
            },
            new MenuItem
            {
                Name = "Coca-Cola",
                Description = "0,5 literes üdítőital.",
                Price = 750m,
                MenuCategoryId = categoryIds["Italok"]
            },
            new MenuItem
            {
                Name = "Bruschetta",
                Description = "Pirított kenyér paradicsommal és bazsalikommal.",
                Price = 1590m,
                MenuCategoryId = categoryIds["Előételek"]
            },
            new MenuItem
            {
                Name = "Paradicsomleves",
                Description = "Paradicsomleves friss bazsalikommal.",
                Price = 1490m,
                MenuCategoryId = categoryIds["Levesek"]
            },
            new MenuItem
            {
                Name = "Gombás rizottó",
                Description = "Krémes rizottó gombával.",
                Price = 2990m,
                MenuCategoryId = categoryIds["Főételek"]
            },
            new MenuItem
            {
                Name = "Palacsinta",
                Description = "Kakaós palacsinta.",
                Price = 990m,
                MenuCategoryId = categoryIds["Desszertek"]
            },
            new MenuItem
            {
                Name = "Ásványvíz",
                Description = "0,5 literes szénsavmentes víz.",
                Price = 490m,
                MenuCategoryId = categoryIds["Italok"]
            }
        };

        if (!await context.MenuItems.AnyAsync())
        {
            context.MenuItems.AddRange(menuItems);
            await context.SaveChangesAsync();
        }

        // Restaurant tables
        if (!await context.RestaurantTables.AnyAsync())
        {
            for (int i = 1; i <= 5; i++)
            {
                context.RestaurantTables.Add(new RestaurantTable
                {
                    Name = $"{i}. asztal",
                    AccessCode = await TableAccessCodeGenerator.GenerateAsync(context)
                });
                await context.SaveChangesAsync();
            }
        }
    }
}
