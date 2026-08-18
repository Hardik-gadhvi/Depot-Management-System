using Application.Interfaces;
using Infrastructure.Caching;
using Infrastructure.Data;
using Infrastructure.Repositories;
using Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure
{
    /// <summary>
    /// Single registration point for everything Infrastructure owns. Keeping it here
    /// rather than in Program.cs means a new service cannot be added without the
    /// author seeing the list it belongs to — the omission that left five controllers
    /// unresolvable at runtime.
    /// </summary>
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.AddDbContext<DataContext>(options =>
                options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

            AddCaching(services, configuration);

            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<IDocumentNumberGenerator, DocumentNumberGenerator>();

            // The one repository. IGenericRepository<> was kept alongside it while
            // services were converted; nothing referenced it any more, so it is
            // gone rather than left as a second way to do the same thing.
            services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

            // Security
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IJwtTokenService, JwtTokenService>();
            services.AddSingleton<IPasswordHasher, PasswordHasher>();

            // Organization
            services.AddScoped<IDivisionService, DivisionService>();
            services.AddScoped<IDepotService, DepotService>();
            services.AddScoped<IRoleService, RoleService>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IProfileService, ProfileService>();

            // Inventory master data
            services.AddScoped<IPartCategoryService, PartCategoryService>();
            services.AddScoped<IPartService, PartService>();

            // Procurement
            services.AddScoped<IPurchaseRequestService, PurchaseRequestService>();
            services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
            services.AddScoped<IGoodsReceiptService, GoodsReceiptService>();

            // Reporting
            services.AddScoped<IDashboardService, DashboardService>();
            services.AddScoped<IReportService, ReportService>();
            services.AddScoped<ISearchService, SearchService>();
            services.AddScoped<INotificationService, NotificationService>();

            // Stock
            services.AddScoped<IStockService, StockService>();

            // Tyres
            services.AddScoped<ITyreService, TyreService>();
            services.AddScoped<IStockIssueService, StockIssueService>();

            return services;
        }

        /// <summary>
        /// Redis when a connection string is present, an in-process store when it
        /// is not.
        ///
        /// The fallback is deliberate rather than a convenience: a developer
        /// without Redis running should get a working application, and caching is
        /// an optimisation — it must never be the reason the app will not start.
        /// Both paths sit behind <see cref="ICacheService"/>, so no calling code
        /// knows which one is active.
        /// </summary>
        private static void AddCaching(IServiceCollection services, IConfiguration configuration)
        {
            var redisConnection = configuration.GetConnectionString("Redis");

            if (!string.IsNullOrWhiteSpace(redisConnection))
            {
                services.AddStackExchangeRedisCache(options =>
                {
                    options.Configuration = redisConnection;
                    // Namespaced so a shared Redis instance cannot collide with
                    // another application's keys.
                    options.InstanceName = "dms:";
                });
            }
            else
            {
                services.AddDistributedMemoryCache();
            }

            services.AddSingleton<ICacheService, DistributedCacheService>();
        }
    }
}
