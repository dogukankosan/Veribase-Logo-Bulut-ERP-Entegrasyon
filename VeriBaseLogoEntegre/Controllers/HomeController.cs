using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeriBaseLogoEntegre.Models;
using VeriBaseLogoEntegre.Services.Interfaces;

namespace VeriBaseLogoEntegre.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogService _logService;
        public HomeController(ILogService logService)
        {
            _logService = logService;
        }
        public IActionResult Index()
        {
            return RedirectToAction("Index", "Settings");
        }
        public async Task<IActionResult> Logs(LogSeverity? level, DateTime? fromDate, DateTime? toDate, string? search)
        {
            var logs = await _logService.GetLogsAsync(level, fromDate, toDate, search, maxCount: 1000);
            ViewBag.SelectedLevel = level;
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
            ViewBag.Search = search;
            return View(logs);
        }
        public async Task<IActionResult> ExportLogs(LogSeverity? level, DateTime? fromDate, DateTime? toDate, string? search)
        {
            var logs = (await _logService.GetLogsAsync(level, fromDate, toDate, search, maxCount: 50000)).ToList();
            using XLWorkbook workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Loglar");
            string[] headers = { "Tarih", "Seviye", "Kaynak", "Mesaj", "Hata Detayý" };
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = ws.Cell(1, i + 1);
                cell.Value = headers[i];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#212529");
                cell.Style.Font.FontColor = XLColor.White;
            }
            int row = 2;
            foreach (LogEntry log in logs)
            {
                ws.Cell(row, 1).Value = log.CreatedAt;
                ws.Cell(row, 1).Style.DateFormat.Format = "dd.mm.yyyy hh:mm:ss";
                ws.Cell(row, 2).Value = log.Level.ToString();
                ws.Cell(row, 3).Value = log.Source;
                ws.Cell(row, 4).Value = log.Message;
                ws.Cell(row, 5).Value = log.ExceptionDetail ?? "";
                XLColor? rowColor = log.Level switch
                {
                    LogSeverity.Error => XLColor.FromHtml("#f8d7da"),
                    LogSeverity.Warning => XLColor.FromHtml("#fff3cd"),
                    LogSeverity.Success => XLColor.FromHtml("#d1e7dd"),
                    _ => null
                };
                if (rowColor != null)
                    ws.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = rowColor;
                row++;
            }
            if (logs.Count > 0)
                ws.Range(1, 1, row - 1, headers.Length).SetAutoFilter();
            ws.SheetView.FreezeRows(1);
            ws.Columns().AdjustToContents();
            if (ws.Column(4).Width > 60) ws.Column(4).Width = 60;
            if (ws.Column(5).Width > 60) ws.Column(5).Width = 60;
            using MemoryStream stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;
            string fileName = $"Loglar_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
            return File(stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
        }
        [HttpPost]
        public async Task<IActionResult> DeleteSelectedLogs(long[] ids, LogSeverity? level, DateTime? fromDate, DateTime? toDate, string? search)
        {
            var result = await _logService.DeleteLogsByIdsAsync(ids);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] =
                result.Success ? $"{ids?.Length ?? 0} log kaydý silindi." : $"Silme baþarýsýz: {result.ErrorMessage}";
            return RedirectToAction(nameof(Logs), new
            {
                level,
                fromDate = fromDate?.ToString("yyyy-MM-dd"),
                toDate = toDate?.ToString("yyyy-MM-dd"),
                search
            });
        }
        [HttpPost]
        public async Task<IActionResult> DeleteAllLogs()
        {
            var result = await _logService.DeleteAllLogsAsync();
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] =
                result.Success ? "Tüm log kayýtlarý silindi." : $"Silme baþarýsýz: {result.ErrorMessage}";
            return RedirectToAction(nameof(Logs));
        }
        /// <summary>
        /// Beklenmeyen exception'lar (500 Internal Server Error) burada karþýlanýr.
        /// Giriþ yapmamýþ kullanýcý bile bu sayfayý görebilmeli (login sýrasýnda hata olursa dahi).
        /// </summary>
        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View();
        }
        /// <summary>
        /// 404, 403 gibi exception fýrlatmayan ama hatalý HTTP durum kodlarý için.
        /// UseStatusCodePagesWithReExecute("/Home/StatusCode/{0}") tarafýndan çaðrýlýr.
        /// Not: Metod adý "StatusCode" DEÐÝL - ControllerBase.StatusCode(int) ile çakýþmasýn diye
        /// "StatusCodePage" kullanýldý, Route attribute'u URL'i eskisiyle ayný tutuyor.
        /// </summary>
        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        [Route("Home/StatusCode/{code:int}")]
        public IActionResult StatusCodePage(int code)
        {
            ViewBag.StatusCode = code;
            return View("StatusCode");
        }
    }
}