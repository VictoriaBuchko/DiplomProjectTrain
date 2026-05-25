using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using train4.Services.Implementation;
using train4.Services.Interfaces;

namespace train4
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // === Data Protection (шифрування сесії) ===
            builder.Services.AddDataProtection();
            builder.Services.AddAntiforgery(options =>
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);

            // === Сесії ===
            builder.Services.AddDistributedMemoryCache();
            builder.Services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(30);
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            });

            // === Cookie Authentication ===
            // Дозволяє використовувати [Authorize] атрибути на контролерах
            builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.LoginPath = "/Account/Login";
                    options.AccessDeniedPath = "/Account/AccessDenied";
                    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
                    options.SlidingExpiration = true;
                    options.Cookie.HttpOnly = true;
                    options.Cookie.IsEssential = true;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                });

            // Доступ до HttpContext (потрібен для BaseDatabaseService)
            builder.Services.AddHttpContextAccessor();

            // === Реєстрація сервісів ===
            builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
            builder.Services.AddScoped<IStationService, StationService>();
            builder.Services.AddScoped<ITrainService, TrainService>();
            builder.Services.AddScoped<IScheduleService, ScheduleService>();
            builder.Services.AddScoped<ITicketService, TicketService>();
            builder.Services.AddScoped<IAccountingService, AccountingService>();
            builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
            builder.Services.AddScoped<IScheduleRouteService, ScheduleRouteService>();

            // Singleton — один екземпляр на весь час роботи застосунку,
            // щоб лічильники спроб входу зберігались між запитами
            builder.Services.AddSingleton<LoginProtectionService>();

            // RailwayDbContext не реєструється — всі сервіси працюють через Npgsql напряму
            builder.Services.AddControllersWithViews();

            var app = builder.Build();

            // === Middleware pipeline ===
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseRouting();
            app.UseSession();           // Важливо: до UseAuthentication
            app.UseAuthentication();    // Обробляє Cookie — має бути перед UseAuthorization
            app.UseAuthorization();

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");

            app.Run();
        }
    }
}