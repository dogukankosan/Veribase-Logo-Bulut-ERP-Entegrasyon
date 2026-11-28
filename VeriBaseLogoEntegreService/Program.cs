using VeriBaseLogoEntegreService;
using VeriBaseLogoEntegreService.Data;
using VeriBaseLogoEntegreService.Services;
using VeriBaseLogoEntegreService.Services.Interfaces;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "VeriBase Logo Entegrasyon Servisi";
});
// --- Ayný DB, ayný ayarlar - web projesiyle BÝREBÝR ayný kod mantýðý ---
builder.Services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();
builder.Services.AddHttpClient("default", client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddScoped<ILogService, LogService>();
builder.Services.AddScoped<IEncryptionService, EncryptionService>();
builder.Services.AddScoped<IBulutERPSettingsService, BulutERPSettingsService>();
builder.Services.AddScoped<IVeribaseSettingsService, VeribaseSettingsService>();
// --- Sipariþ senkronizasyonu ---
builder.Services.AddScoped<IVeribaseOrderService, VeribaseOrderService>();
builder.Services.AddScoped<ILogoOrderService, LogoOrderService>();
builder.Services.AddScoped<IOrderSyncService, OrderSyncService>();
builder.Services.AddHostedService<SyncWorker>();
var host = builder.Build();
host.Run();