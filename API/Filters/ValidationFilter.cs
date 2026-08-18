using Core.Common;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace API.Filters
{
    /// <summary>
    /// Runs the FluentValidation validator for every action argument that has one,
    /// before the action body executes.
    ///
    /// Applied globally rather than per-action so a new endpoint is validated the
    /// moment its validator exists — there is no attribute to forget. Arguments
    /// without a registered validator simply pass through.
    /// </summary>
    public sealed class ValidationFilter : IAsyncActionFilter
    {
        private readonly IServiceProvider _services;

        public ValidationFilter(IServiceProvider services)
        {
            _services = services;
        }

        public async Task OnActionExecutionAsync(
            ActionExecutingContext context,
            ActionExecutionDelegate next)
        {
            var failures = new List<string>();

            foreach (var argument in context.ActionArguments.Values)
            {
                if (argument is null)
                {
                    continue;
                }

                var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());

                if (_services.GetService(validatorType) is not IValidator validator)
                {
                    continue;
                }

                var result = await validator.ValidateAsync(
                    new ValidationContext<object>(argument),
                    context.HttpContext.RequestAborted);

                if (!result.IsValid)
                {
                    failures.AddRange(result.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}"));
                }
            }

            if (failures.Count > 0)
            {
                var payload = ApiErrorResponse.Create(
                    "One or more validation errors occurred.",
                    context.HttpContext.TraceIdentifier,
                    failures);

                context.Result = new UnprocessableEntityObjectResult(payload);
                return;
            }

            await next();
        }
    }
}
