namespace VeriBaseLogoEntegreService
{
    /// <summary>
    /// Periyodik olarak Veribase'den sipariþ çekip Logo'ya aktaran arka plan servisi.
    /// </summary>
    public class SyncWorker : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IConfiguration _configuration;
        private readonly ILogger<SyncWorker> _consoleLogger;
        private const string Source = nameof(SyncWorker);

        public SyncWorker(
            IServiceProvider serviceProvider,
            IConfiguration configuration,
            ILogger<SyncWorker> consoleLogger)
        {
            _serviceProvider = serviceProvider;
            _configuration = configuration;
            _consoleLogger = consoleLogger;
        }
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            int intervalMinutes = _configuration.GetValue<int?>("Sync:IntervalMinutes") ?? 30;
            _consoleLogger.LogInformation(
                "SyncWorker baþlatýldý. Çalýþma sýklýðý: {IntervalMinutes} dakika", intervalMinutes);
            using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));
            await RunSingleSyncCycleAsync(stoppingToken);
            try
            {
                while (await timer.WaitForNextTickAsync(stoppingToken))
                {
                    await RunSingleSyncCycleAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                _consoleLogger.LogInformation("SyncWorker durduruluyor.");
            }
        }
        private async Task RunSingleSyncCycleAsync(CancellationToken stoppingToken)
        {
            using var scope = _serviceProvider.CreateScope();
            var logService = scope.ServiceProvider.GetRequiredService<Services.Interfaces.ILogService>();
            try
            {
                await logService.LogInfoAsync(Source, "Senkronizasyon turu baþladý.");
                var orderSyncService = scope.ServiceProvider.GetRequiredService<Services.Interfaces.IOrderSyncService>();
                await orderSyncService.RunSyncCycleAsync();
                await logService.LogSuccessAsync(Source, "Senkronizasyon turu tamamlandý.");
            }
            catch (Exception ex)
            {
                try
                {
                    await logService.LogErrorAsync(Source, "Senkronizasyon turu sýrasýnda beklenmeyen hata", ex);
                }
                catch
                {
                    _consoleLogger.LogError(ex, "KRÝTÝK: Senkronizasyon hatasý VE loglama da baþarýsýz oldu!");
                }
            }
        }
    }
}