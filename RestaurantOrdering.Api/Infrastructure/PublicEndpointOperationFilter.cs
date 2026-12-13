using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace RestaurantOrdering.Api.Infrastructure;

/// <summary>
/// Overrides the global API authentication requirement for public endpoints
/// </summary>
public class PublicEndpointOperationFilter : IOperationFilter
{
    /// <inheritdoc />
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var method = context.MethodInfo;
        var controller = method.DeclaringType;
        var requiresAuthorization = method.IsDefined(typeof(AuthorizeAttribute), true) ||
            controller?.IsDefined(typeof(AuthorizeAttribute), true) == true;
        var allowsAnonymous = method.IsDefined(typeof(AllowAnonymousAttribute), true) ||
            controller?.IsDefined(typeof(AllowAnonymousAttribute), true) == true;

        if (!requiresAuthorization || allowsAnonymous)
            operation.Security = [];
    }
}
