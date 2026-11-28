namespace VeriBaseLogoEntegreService.Services.Interfaces
{
    public interface IOrderSyncService
    {
        /// <summary>Tek bir senkronizasyon turunu çalıştırır - SyncWorker tarafından çağrılır.</summary>
        Task RunSyncCycleAsync();
    }
}