using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Application
{
    public static class DependencyInjection
    {
        /// <summary>
        /// Registers every <see cref="AbstractValidator{T}"/> in this assembly.
        /// Scanning rather than listing them means adding a validator is a
        /// one-file change and cannot be forgotten at the registration site.
        /// </summary>
        public static IServiceCollection AddApplication(this IServiceCollection services)
        {
            services.AddValidatorsFromAssemblyContaining(
                typeof(DependencyInjection),
                ServiceLifetime.Scoped);

            return services;
        }
    }
}
