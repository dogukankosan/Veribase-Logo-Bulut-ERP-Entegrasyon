using Dapper;
using VeriBaseLogoEntegreService.Data;
using VeriBaseLogoEntegreService.Models;
using VeriBaseLogoEntegreService.Services.Interfaces;

namespace VeriBaseLogoEntegreService.Services
{
    public class OrderSyncService : IOrderSyncService
    {
        private const string Source = nameof(OrderSyncService);
        private const string TargetStoreCode = "1000001"; // OPTİ PHARMA - sadece bu depo işlenir
        private const int ReconciliationBatchSize = 50;

        private readonly IDbConnectionFactory _connectionFactory;
        private readonly IVeribaseOrderService _veribaseOrderService;
        private readonly ILogoOrderService _logoOrderService;
        private readonly ILogService _logService;
        private readonly int _windowDays;

        public OrderSyncService(
            IDbConnectionFactory connectionFactory,
            IVeribaseOrderService veribaseOrderService,
            ILogoOrderService logoOrderService,
            ILogService logService,
            IConfiguration configuration)
        {
            _connectionFactory = connectionFactory;
            _veribaseOrderService = veribaseOrderService;
            _logoOrderService = logoOrderService;
            _logService = logService;
            _windowDays = configuration.GetValue<int?>("Sync:WindowDays") ?? 7;
        }
        public async Task RunSyncCycleAsync()
        {
            await SyncNewOrdersAsync();
            await ReconcileTransferredOrdersAsync();
            await RetryOldPendingOrdersAsync();
        }
        private async Task SyncNewOrdersAsync()
        {
            DateTime fromDate = DateTime.Now.AddDays(-_windowDays);
            DateTime toDate = DateTime.Now;
            var ordersResult = await _veribaseOrderService.GetOrdersWindowedAsync(fromDate, toDate);
            if (!ordersResult.Success)
            {
                await _logService.LogErrorAsync(Source, $"Veribase sipariş çekme hatası: {ordersResult.ErrorMessage}");
                return;
            }
            await _logService.LogInfoAsync(Source,
                $"{fromDate:yyyy-MM-dd HH:mm:ss} - {toDate:yyyy-MM-dd HH:mm:ss} aralığında {ordersResult.Orders.Count} sipariş bulundu.");
            int aktarilan = 0, atlanan = 0, hatali = 0;
            foreach (VeribaseOrder order in ordersResult.Orders)
            {
                try
                {
                    if (order.StoreCode != TargetStoreCode)
                    {
                        atlanan++;
                        continue;
                    }
                    if (await AlreadyProcessedAsync(order.Id))
                        continue;
                    await InsertPendingAsync(order);
                    var createResult = await _logoOrderService.CreateSalesOrderAsync(order);
                    if (createResult.Success)
                    {
                        await MarkAsTransferredAsync(order.Id, createResult.LogoOrderNo!);
                        aktarilan++;
                    }
                    else
                    {
                        await MarkAsErrorAsync(order.Id, createResult.ErrorMessage ?? "Bilinmeyen hata");
                        hatali++;
                    }
                }
                catch (Exception ex)
                {
                    await _logService.LogErrorAsync(Source, $"Sipariş {order.Id} işlenirken beklenmeyen hata", ex);
                    hatali++;
                }
            }
            await _logService.LogSuccessAsync(Source,
                $"Senkronizasyon tamamlandı. Aktarılan: {aktarilan}, Atlanan (farklı depo): {atlanan}, Hatalı: {hatali}");
        }
        // ==================== 2) AKTARILDI İŞARETLİLERİN LOGO'DA GERÇEKTEN VAR MI DOĞRULAMASI ====================
        private async Task ReconcileTransferredOrdersAsync()
        {
            try
            {
                var transferred = await GetTransferredOrdersAsync();
                if (transferred.Count == 0)
                {
                    await _logService.LogInfoAsync(Source, "Doğrulanacak aktarılmış sipariş yok.");
                    return;
                }
                int toplamKontrol = 0, silinmisSayisi = 0;
                foreach (var batch in transferred.Chunk(ReconciliationBatchSize))
                {
                    var slipNumbers = batch.Select(b => b.LogoSlipNo).ToList();
                    toplamKontrol += slipNumbers.Count;
                    var checkResult = await _logoOrderService.CheckSlipNumbersExistAsync(slipNumbers);
                    if (!checkResult.Success)
                    {
                        await _logService.LogErrorAsync(Source,
                            $"Reconciliation sorgusu başarısız (batch {slipNumbers.Count} kayıt): {checkResult.ErrorMessage}");
                        continue;
                    }
                    foreach (var item in batch)
                    {
                        if (!checkResult.ExistingSlipNumbers.Contains(item.LogoSlipNo))
                        {
                            await ResetToPendingAsync(item.VeribaseSiparisId, item.LogoSlipNo);
                            silinmisSayisi++;
                        }
                    }
                }
                if (silinmisSayisi > 0)
                {
                    await _logService.LogWarningAsync(Source,
                        $"Reconciliation: {toplamKontrol} sipariş kontrol edildi, {silinmisSayisi} tanesi Logo'da bulunamadı (silinmiş), yeniden kuyruğa alındı.");
                }
                else
                {
                    await _logService.LogInfoAsync(Source, $"Reconciliation: {toplamKontrol} sipariş kontrol edildi, hepsi Logo'da mevcut.");
                }
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "ReconcileTransferredOrdersAsync beklenmeyen hata", ex);
            }
        }
        /// <summary>
        /// kalan siparişleri, kaydedilmiş SiparisTarihi'ni kullanarak Veribase'e
        /// dar/özel bir sorguyla tekrar sorar. Bu, hem reconciliation'ın hem

        /// </summary>
        private async Task RetryOldPendingOrdersAsync()
        {
            try
            {
                DateTime windowStart = DateTime.Now.AddDays(-_windowDays);
                var stuckOrders = await GetOldPendingOrdersAsync(windowStart);
                if (stuckOrders.Count == 0)
                {
                    await _logService.LogInfoAsync(Source, "bekleyen sipariş yok.");
                    return;
                }
                await _logService.LogInfoAsync(Source, $"{stuckOrders.Count} adet eski 'Bekliyor' sipariş için özel sorgu deneniyor.");
                int bulunan = 0, bulunamayan = 0, hatali = 0;
                foreach (var stuck in stuckOrders)
                {
                    if (stuck.SiparisTarihi == null)
                    {
                        // Tarihi bilinmiyorsa (eski veri, migrasyon öncesi kayıt) hiçbir şey yapamayız.
                        continue;
                    }
                    try
                    {
                        var singleResult = await _veribaseOrderService.GetSingleOrderByKnownDateAsync(
                            stuck.VeribaseSiparisId, stuck.SiparisTarihi.Value);
                        if (!singleResult.Success)
                        {
                            await _logService.LogErrorAsync(Source,
                                $"Sipariş {stuck.VeribaseSiparisId} özel sorgusu başarısız: {singleResult.ErrorMessage}");
                            hatali++;
                            continue;
                        }
                        if (singleResult.Order == null)
                        {
                            // Veribase'de de bulunamadı - orijinal sipariş silinmiş/iptal olmuş olabilir.
                            bulunamayan++;
                            continue;
                        }
                        if (singleResult.Order.StoreCode != TargetStoreCode)
                        {
                            // Depo artık uygun değilse (nadiren olur) atla.
                            continue;
                        }
                        var createResult = await _logoOrderService.CreateSalesOrderAsync(singleResult.Order);
                        if (createResult.Success)
                        {
                            await MarkAsTransferredAsync(singleResult.Order.Id, createResult.LogoOrderNo!);
                            bulunan++;
                        }
                        else
                        {
                            await MarkAsErrorAsync(singleResult.Order.Id, createResult.ErrorMessage ?? "Bilinmeyen hata");
                            hatali++;
                        }
                    }
                    catch (Exception ex)
                    {
                        await _logService.LogErrorAsync(Source, $"Eski bekleyen sipariş {stuck.VeribaseSiparisId} işlenirken hata", ex);
                        hatali++;
                    }
                }
                await _logService.LogSuccessAsync(Source,
                    $"Eski bekleyen siparişler tamamlandı. Aktarılan: {bulunan}, Veribase'de bulunamayan: {bulunamayan}, Hatalı: {hatali}");
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(Source, "RetryOldPendingOrdersAsync beklenmeyen hata", ex);
            }
        }
        // ==================== DB ERİŞİM METODLARI ====================
        private async Task<bool> AlreadyProcessedAsync(long veribaseOrderId)
        {
            using var connection = _connectionFactory.CreateConnection();
            int count = await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM SiparisAktarimlari WHERE VeribaseSiparisId = @Id AND Durum IN (1, 2)",
                new { Id = veribaseOrderId });
            return count > 0;
        }
        private async Task InsertPendingAsync(VeribaseOrder order)
        {
            using var connection = _connectionFactory.CreateConnection();
            int exists = await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM SiparisAktarimlari WHERE VeribaseSiparisId = @Id",
                new { Id = order.Id });
            DateTime? siparisTarihi = order.ApprovalDate ?? order.OrderDate;
            if (exists == 0)
            {
                await connection.ExecuteAsync(
                    @"INSERT INTO SiparisAktarimlari (VeribaseSiparisId, VeribaseSiparisNo, Durum, OlusturmaTarihi, SiparisTarihi)
                      VALUES (@Id, @No, 0, @Now, @SiparisTarihi)",
                    new { Id = order.Id, No = order.Id.ToString(), Now = DateTime.Now, SiparisTarihi = siparisTarihi });
            }
            else
            {
                // Kayıt zaten vardı (örn. daha önce silinmiş, yeniden bulunmuş) - tarihi güncelle.
                await connection.ExecuteAsync(
                    "UPDATE SiparisAktarimlari SET SiparisTarihi = @SiparisTarihi WHERE VeribaseSiparisId = @Id AND SiparisTarihi IS NULL",
                    new { Id = order.Id, SiparisTarihi = siparisTarihi });
            }
        }
        private async Task MarkAsTransferredAsync(long veribaseOrderId, string logoOrderNo)
        {
            using var connection = _connectionFactory.CreateConnection();
            await connection.ExecuteAsync(
                @"UPDATE SiparisAktarimlari SET
                      Durum = 1, LogoFaturaNo = @LogoOrderNo, AktarimTarihi = @Now, HataMesaji = NULL
                  WHERE VeribaseSiparisId = @Id",
                new { Id = veribaseOrderId, LogoOrderNo = logoOrderNo, Now = DateTime.Now });
        }
        private async Task MarkAsErrorAsync(long veribaseOrderId, string errorMessage)
        {
            using var connection = _connectionFactory.CreateConnection();
            await connection.ExecuteAsync(
                @"UPDATE SiparisAktarimlari SET Durum = 2, HataMesaji = @Error, AktarimTarihi = @Now
                  WHERE VeribaseSiparisId = @Id",
                new { Id = veribaseOrderId, Error = errorMessage, Now = DateTime.Now });
        }
        private async Task<List<(long VeribaseSiparisId, string LogoSlipNo)>> GetTransferredOrdersAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            var rows = await connection.QueryAsync<(long VeribaseSiparisId, string LogoSlipNo)>(
                "SELECT VeribaseSiparisId, LogoFaturaNo FROM SiparisAktarimlari WHERE Durum = 1 AND LogoFaturaNo IS NOT NULL");
            return rows.ToList();
        }
        private async Task ResetToPendingAsync(long veribaseOrderId, string logoSlipNo)
        {
            using var connection = _connectionFactory.CreateConnection();
            await connection.ExecuteAsync(
                @"UPDATE SiparisAktarimlari SET
                      Durum = 0, HataMesaji = @Note, LogoFaturaNo = NULL
                  WHERE VeribaseSiparisId = @Id",
                new
                {
                    Id = veribaseOrderId,
                    Note = $"Logo'da '{logoSlipNo}' numaralı sipariş bulunamadı (silinmiş olabilir) - {DateTime.Now:dd.MM.yyyy HH:mm} tarihinde yeniden kuyruğa alındı."
                });
        }
        private async Task<List<(long VeribaseSiparisId, DateTime? SiparisTarihi)>> GetOldPendingOrdersAsync(DateTime windowStart)
        {
            using var connection = _connectionFactory.CreateConnection();
            var rows = await connection.QueryAsync<(long VeribaseSiparisId, DateTime? SiparisTarihi)>(
                @"SELECT VeribaseSiparisId, SiparisTarihi
                  FROM SiparisAktarimlari
                  WHERE Durum = 0 AND (SiparisTarihi IS NULL OR SiparisTarihi < @WindowStart)",
                new { WindowStart = windowStart });
            return rows.ToList();
        }
    }
}