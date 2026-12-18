using ECommerce.Application.Interfaces.Email;
using ECommerce.Application.Interfaces.Identity;
using ECommerce.Application.Interfaces.Images;
using ECommerce.Application.Interfaces.Payment;
using ECommerce.Domain.Interfaces;
using ECommerce.Domain.Interfaces.CatalogInterfaces;
using ECommerce.Domain.Interfaces.OrderInterfaces;
using ECommerce.Domain.Interfaces.UserInterfaces;
using ECommerce.Infrastructure.BackgroundJobs;
using ECommerce.Infrastructure.ExternalServices.Cloudinary;
using ECommerce.Infrastructure.ExternalServices.Email;
using ECommerce.Infrastructure.ExternalServices.Payment;
using ECommerce.Infrastructure.Identity;
using ECommerce.Infrastructure.Persistence.DbContext;
using ECommerce.Infrastructure.Persistence.Seeders;
using ECommerce.Infrastructure.Repositories;
using ECommerce.Infrastructure.Repositories.CatalogRepositories;
using ECommerce.Infrastructure.Repositories.OrderRepositories;
using ECommerce.Infrastructure.Repositories.UserRepositories;
using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;


namespace ECommerce.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        // 1. Register the Database Context
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(connectionString, b => b.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)));

        services.Configure<StripeSettings>(configuration.GetSection("StripeSettings"));

        // 2. Register Repositories & Unit of Work
        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IStockReservationRepository, StockReservationRepository>();
        services.AddScoped<ICouponUsageRepository, CouponUsageRepository>();
        services.AddScoped<ICouponRepository, CouponRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IWishlistItemRepository, WishlistItemRepository>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IBrandRepository, BrandRepository>();

        // 3. Register External Services
        services.AddOptions<MailjetSettings>()
            .Bind(configuration.GetSection("MailjetSettings"))
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.ApiKey) &&
                        !string.IsNullOrWhiteSpace(settings.SecretKey) &&
                        !string.IsNullOrWhiteSpace(settings.SenderEmail) &&
                        !string.IsNullOrWhiteSpace(settings.SenderName),
                        "MailjetSettings configuration is invalid.")
            .ValidateOnStart();
        services.AddHttpClient<IEmailService, MailjetEmailService>(
                            client =>
                            {
                                client.BaseAddress = new Uri(
                                    "https://api.mailjet.com/");

                                client.Timeout = TimeSpan.FromSeconds(30);
                            });
        services.AddOptions<AuthLinkSettings>()
                .Bind(configuration.GetSection("AuthLinkSettings"))
                .Validate(settings =>
                    Uri.TryCreate(
                        settings.EmailConfirmationUrl,
                        UriKind.Absolute,
                        out var uri) &&
                    uri.Scheme == Uri.UriSchemeHttps,
                    "Invalid email confirmation URL.")
                .ValidateOnStart();
        services.AddOptions<CloudinarySettings>()
                .Bind(configuration.GetSection("CloudinarySettings"))
                .Validate(settings =>
                    !string.IsNullOrWhiteSpace(settings.CloudName) &&
                    !string.IsNullOrWhiteSpace(settings.ApiKey) &&
                    !string.IsNullOrWhiteSpace(settings.ApiSecret),
                    "CloudinarySettings configuration is invalid.")
                .ValidateOnStart();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IImageService, CloudinaryImageService>();

        // 4. Register Seeders
        services.AddScoped<RoleSeeder>();
        services.Configure<AdminSeedSettings>(
                configuration.GetSection("AdminSeedSettings"));
        services.AddScoped<AdminSeeder>();
        // services.AddScoped<CategorySeeder>();

        // 5. Register Background Jobs (Hosted Services)
        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
        .UseSqlServerStorage(configuration.GetConnectionString("DefaultConnection")));

        services.AddHangfireServer();

        services.AddScoped<StockReservationCleanupJob>();

        // 6. Register Identity
        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
        {
            // 1. (Password Settings)
            options.Password.RequireDigit = true;    
            options.Password.RequireLowercase = true;   
            options.Password.RequireUppercase = true;        
            options.Password.RequireNonAlphanumeric = true;     
            options.Password.RequiredLength = 8;             
            options.Password.RequiredUniqueChars = 4;           

            // 2.  (Lockout Settings)
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15); 
            options.Lockout.MaxFailedAccessAttempts = 5;                      
            options.Lockout.AllowedForNewUsers = true;                      

            // 3. (User Settings)
            options.User.RequireUniqueEmail = true;           
            options.User.AllowedUserNameCharacters =            
                "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";

            // (Sign-in Settings)
            options.SignIn.RequireConfirmedEmail = true;      
            options.SignIn.RequireConfirmedPhoneNumber = false; 
        })
        .AddRoles<IdentityRole<Guid>>()
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddDefaultTokenProviders();

        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<JwtTokenService>();
        services.AddScoped<RefreshTokenService>();

        return services;
    }
}
