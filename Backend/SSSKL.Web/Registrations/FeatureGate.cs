using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SSSKL.Application.Shared;

namespace SSSKL.Web.Registrations;

/// <summary>
/// Marks a controller or action as part of a feature admins can switch off (<see cref="Domain.Constants.AppFeatures"/>).
/// While it is off, <see cref="FeatureGateFilter"/> answers 404 <c>feature_disabled</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class FeatureGateAttribute(string feature) : Attribute
{
    public string Feature { get; } = feature;
}

/// <summary>
/// Refuses requests to a switched-off feature with 404 ProblemDetails <c>code: feature_disabled</c>, for everyone,
/// admins included (they switch it back on in Globale instellingen). A resource filter, so authentication and the
/// other authorization filters have answered first.
/// </summary>
public sealed class FeatureGateFilter(IFeatureSwitches features) : IAsyncResourceFilter
{
    public const string Code = "feature_disabled";

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var gates = context.ActionDescriptor.EndpointMetadata.OfType<FeatureGateAttribute>().Select(g => g.Feature).ToList();
        if (gates.Count > 0)
        {
            var disabled = await features.GetDisabledAsync(context.HttpContext.RequestAborted);
            if (gates.Any(disabled.Contains))
            {
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "Feature disabled",
                    Detail = "Deze functie staat uit.",
                    Type = "https://ssskl.scoutingwilo.nl/problems/" + Code
                };
                problem.Extensions["code"] = Code;
                context.Result = new ObjectResult(problem) { StatusCode = StatusCodes.Status404NotFound };
                return;
            }
        }
        await next();
    }
}
