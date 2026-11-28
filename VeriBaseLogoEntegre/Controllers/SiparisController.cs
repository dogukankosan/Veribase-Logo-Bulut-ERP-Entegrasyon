using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using VeriBaseLogoEntegre.Models;
using VeriBaseLogoEntegre.Services.Interfaces;

namespace VeriBaseLogoEntegre.Controllers
{
    public class SiparisController : Controller
    {
        private readonly ISiparisAktarimService _siparisAktarimService;
        private readonly IBulutERPSettingsService _bulutErpService;
        private readonly IVeribaseSettingsService _veribaseService;
        public SiparisController(
            ISiparisAktarimService siparisAktarimService,
            IBulutERPSettingsService bulutErpService,
            IVeribaseSettingsService veribaseService)
        {
            _siparisAktarimService = siparisAktarimService;
            _bulutErpService = bulutErpService;
            _veribaseService = veribaseService;
        }
        /// <summary>
        /// Ayarlar (Bulut ERP + Veribase) ikisi de dolu değilse, kullanıcıyı önce
        /// Ayarlar sayfasına yönlendirir - siparişler tablosu boş/anlamsız görünmesin diye.
        /// </summary>
        private async Task<bool> SettingsAreReadyAsync()
        {
            var bulutErp = await _bulutErpService.GetSettingsAsync();
            var veribase = await _veribaseService.GetSettingsAsync();
            return bulutErp.Success && veribase.Success;
        }
        public async Task<IActionResult> Index(AktarimDurumu? durum, DateTime? fromDate, DateTime? toDate, string? search)
        {
            if (!await SettingsAreReadyAsync())
            {
                TempData["ErrorMessage"] = "Siparişleri görmeden önce Veribase ve Bulut ERP bağlantı ayarlarını doldurup kaydetmeniz gerekiyor.";
                return RedirectToAction("Index", "Settings");
            }
            var siparisler = await _siparisAktarimService.GetAsync(durum, fromDate, toDate, search, maxCount: 500);
            var ozet = await _siparisAktarimService.GetOzetAsync();
            ViewBag.SelectedDurum = durum;
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
            ViewBag.Search = search;
            ViewBag.Ozet = ozet;
            return View(siparisler);
        }
        [HttpPost]
        public async Task<IActionResult> ResetToPending(long veribaseSiparisId, AktarimDurumu? durum, DateTime? fromDate, DateTime? toDate, string? search)
        {
            var result = await _siparisAktarimService.ResetToPendingAsync(veribaseSiparisId);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] =
                result.Success
                    ? $"Sipariş {veribaseSiparisId} tekrar kuyruğa alındı, bir sonraki senkronizasyon turunda denenecek."
                    : $"İşlem başarısız: {result.ErrorMessage}";
            return RedirectToAction(nameof(Index), new
            {
                durum,
                fromDate = fromDate?.ToString("yyyy-MM-dd"),
                toDate = toDate?.ToString("yyyy-MM-dd"),
                search
            });
        }
        /// <summary>Ekrandaki aynı filtrelerle siparişleri gerçek .xlsx dosyası olarak indirir.</summary>
        public async Task<IActionResult> Export(AktarimDurumu? durum, DateTime? fromDate, DateTime? toDate, string? search)
        {
            var siparisler = (await _siparisAktarimService.GetAsync(durum, fromDate, toDate, search, maxCount: 50000)).ToList();
            using XLWorkbook workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Siparisler");
            string[] headers = { "Veribase Sipariş No", "Durum", "Logo Sipariş No", "Oluşturma Tarihi", "Aktarım Tarihi", "Hata / Not" };
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = ws.Cell(1, i + 1);
                cell.Value = headers[i];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#212529");
                cell.Style.Font.FontColor = XLColor.White;
            }
            int row = 2;
            foreach (SiparisAktarim s in siparisler)
            {
                ws.Cell(row, 1).Value = s.VeribaseSiparisNo;
                ws.Cell(row, 2).Value = s.Durum.ToString();
                ws.Cell(row, 3).Value = s.LogoFaturaNo ?? "";
                ws.Cell(row, 4).Value = s.OlusturmaTarihi;
                ws.Cell(row, 4).Style.DateFormat.Format = "dd.mm.yyyy hh:mm:ss";
                if (s.AktarimTarihi.HasValue)
                {
                    ws.Cell(row, 5).Value = s.AktarimTarihi.Value;
                    ws.Cell(row, 5).Style.DateFormat.Format = "dd.mm.yyyy hh:mm:ss";
                }
                ws.Cell(row, 6).Value = s.HataMesaji ?? "";
                XLColor? rowColor = s.Durum switch
                {
                    AktarimDurumu.Aktarildi => XLColor.FromHtml("#d1e7dd"),
                    AktarimDurumu.Hata => XLColor.FromHtml("#f8d7da"),
                    _ => XLColor.FromHtml("#fff3cd")
                };
                ws.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = rowColor;
                row++;
            }
            if (siparisler.Count > 0)
                ws.Range(1, 1, row - 1, headers.Length).SetAutoFilter();
            ws.SheetView.FreezeRows(1);
            ws.Columns().AdjustToContents();
            if (ws.Column(6).Width > 60) ws.Column(6).Width = 60;
            using MemoryStream stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            string fileName = $"Siparisler_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
            return File(stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
        }
    }
}