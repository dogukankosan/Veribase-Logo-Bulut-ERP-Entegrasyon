using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using VeriBaseLogoEntegre.Data;
using VeriBaseLogoEntegre.Services;
using VeriBaseLogoEntegre.Services.Interfaces;

namespace VeriBaseLogoEntegre
{
    public class Program
    {
        public static void Main(string[] args)
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
            // Windows Service olarak kurulduðunda (sc create ile) doðru þekilde çalýþsýn.
            // IIS altýnda deðil, Kestrel'in kendisi doðrudan portu dinliyor.
            builder.Host.UseWindowsService(options =>
            {
                options.ServiceName = "VeriBase Logo Entegrasyon UI";
            });
            builder.Services.AddControllersWithViews(options =>
            {
                options.Filters.Add(new AuthorizeFilter());
                options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
            });
            builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.LoginPath = "/Account/Login";
                    options.AccessDeniedPath = "/Account/Login";
                    options.ExpireTimeSpan = TimeSpan.FromHours(8);
                    options.SlidingExpiration = true;
                    options.Cookie.HttpOnly = true;
                    // SSL YOK - Always kullanýrsak tarayýcý cookie'yi hiç göndermez,
                    // login sonsuz döngüye girer. SameAsRequest = HTTP'de düz, HTTPS'te güvenli.
                    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                    options.Cookie.SameSite = SameSiteMode.Strict;
                });
            builder.Services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();
            builder.Services.AddHttpClient("default", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(20);
            });
            builder.Services.AddScoped<ILogService, LogService>();
            builder.Services.AddScoped<IEncryptionService, EncryptionService>();
            builder.Services.AddScoped<IBulutERPSettingsService, BulutERPSettingsService>();
            builder.Services.AddScoped<IVeribaseSettingsService, VeribaseSettingsService>();
            builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();
            builder.Services.AddScoped<IUserService, UserService>();
            builder.Services.AddScoped<ISiparisAktarimService, SiparisAktarimService>();
            WebApplication app = builder.Build();
            using (var scope = app.Services.CreateScope())
            {
                var userService = scope.ServiceProvider.GetRequiredService<IUserService>();
                userService.EnsureSeedUserAsync().GetAwaiter().GetResult();
            }
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                // UseHsts() KALDIRILDI - SSL yok, tarayýcýya "sadece HTTPS kullan" demek
                // yanlýþ olur, siteye hiç eriþilemez hale gelir.
            }
            // UseHttpsRedirection() KALDIRILDI - SSL zorlamýyoruz, HTTP üzerinden
            // doðrudan çalýþacak.
            app.UseStatusCodePagesWithReExecute("/Home/StatusCode/{0}");
            app.UseStaticFiles();
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Settings}/{action=Index}/{id?}");
            app.Run();
        }
    }
}