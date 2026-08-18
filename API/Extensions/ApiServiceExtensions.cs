using API.Filters;
using Core.Common;
using Microsoft.AspNetCore.Mvc;

namespace API.Extensions
{
    public static class ApiServiceExtensions
    {
        public static IServiceCollection AddDmsControllers(this IServiceCollection services)
        {
            // ValidationFilter is global: every action argument with a registered
            // FluentValidation validator is checked before the action body runs.
            services.AddControllers(options => options.Filters.Add<ValidationFilter>());

            // [ApiController] short-circuits invalid models before the action runs and
            // returns ValidationProblemDetails by default. Overriding the factory keeps
            // model-binding failures on the same contract as every other error.
            services.Configure<ApiBehaviorOptions>(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    var errors = context.ModelState
                        .Where(entry => entry.Value?.Errors.Count > 0)
                        .SelectMany(entry => entry.Value!.Errors
                            .Select(error => string.IsNullOrWhiteSpace(entry.Key)
                                ? error.ErrorMessage
                                : $"{entry.Key}: {error.ErrorMessage}"))
                        .ToArray();

                    var payload = ApiErrorResponse.Create(
                        "One or more validation errors occurred.",
                        context.HttpContext.TraceIdentifier,
                        errors);

                    return new UnprocessableEntityObjectResult(payload);
                };
            });

            return services;
        }
    }
}
