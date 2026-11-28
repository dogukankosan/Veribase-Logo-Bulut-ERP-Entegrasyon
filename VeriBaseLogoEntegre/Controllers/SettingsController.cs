using Microsoft.AspNetCore.Mvc;
using System.Text.RegularExpressions;
using VeriBaseLogoEntegre.Models;
using VeriBaseLogoEntegre.Services.Interfaces;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace VeriBaseLogoEntegre.Controllers
{
    public class SettingsController : Controller
    {
        private readonly IBulutERPSettingsService _bulutErpService;
        private readonly IVeribaseSettingsService _veribaseService;
        private readonly ILogService _logService;
        private static readonly Regex DigitsOnlyRegex = new(@"^\d{1,3}$");
        private static readonly Regex ServerUrlRegex = new(@"^https://[a-zA-Z0-9\-\.]+(:[0-9]+)?(/.*)?$");
        private static readonly Regex MachineIdRegex = new(@"^ERP-[0-9]{1,3}$");
        private static readonly Regex CompanyDomainRegex = new(@"^[a-zA-Z0-9\-]+\.veribase\.com$");
        public SettingsController(
            IBulutERPSettingsService bulutErpService,
            IVeribaseSettingsService veribaseService,
            ILogService logService)
        {
            _bulutErpService = bulutErpService;
            _veribaseService = veribaseService;
            _logService = logService;
        }
        public async Task<IActionResult> Index()
        {
            var bulutErp = await _bulutErpService.GetSettingsAsync();
            var veribase = await _veribaseService.GetSettingsAsync();
            ViewBag.BulutErpSettings = bulutErp.Settings;
            ViewBag.VeribaseSettings = veribase.Settings;
            return View();
        }
        private static List<string> ValidateBulutERP(BulutERPSettings model)
        {
            List<string> errors = new List<string>();
            if (string.IsNullOrWhiteSpace(model.ClientId))
                errors.Add("Client ID boş bırakılamaz.");
            if (string.IsNullOrWhiteSpace(model.ClientSecret))
                errors.Add("Client Secret boş bırakılamaz.");
            if (string.IsNullOrWhiteSpace(model.Username))
                errors.Add("Kullanıcı adı boş bırakılamaz.");
            if (string.IsNullOrWhiteSpace(model.Password))
                errors.Add("Şifre boş bırakılamaz.");
            if (string.IsNullOrWhiteSpace(model.FirmNr))
                errors.Add("Firma No boş bırakılamaz.");
            else if (!DigitsOnlyRegex.IsMatch(model.FirmNr))
                errors.Add("Firma No sadece rakamlardan oluşmalı ve en fazla 3 haneli olmalıdır (örn: 1, 23, 150).");
            else
            {
                int firmNrValue = int.Parse(model.FirmNr);
                if (firmNrValue < 1 || firmNrValue > 999)
                    errors.Add("Firma No 1 ile 999 arasında olmalıdır (0 geçerli bir değer değildir).");
            }
            if (string.IsNullOrWhiteSpace(model.ServerUrl))
                errors.Add("Server URL boş bırakılamaz.");
            else if (!ServerUrlRegex.IsMatch(model.ServerUrl))
                errors.Add("Server URL 'https://' ile başlayan geçerli bir adres olmalıdır (örn: https://sunucu.logo.com.tr).");
            if (string.IsNullOrWhiteSpace(model.MachineID))
                errors.Add("Machine ID boş bırakılamaz.");
            else if (!MachineIdRegex.IsMatch(model.MachineID))
                errors.Add("Machine ID 'ERP-10' formatında olmalıdır - 'ERP-' önekiyle başlayıp rakamla devam etmelidir (örn: ERP-10, ERP-23).");
            return errors;
        }
        private static List<string> ValidateVeribase(VeribaseSettings model)
        {
            List<string> errors = new List<string>();
            if (string.IsNullOrWhiteSpace(model.CompanyDomain))
                errors.Add("Company Domain boş bırakılamaz.");
            else if (!CompanyDomainRegex.IsMatch(model.CompanyDomain))
                errors.Add("Company Domain 'xxx.veribase.com' formatında olmalıdır (örn: optisaglik.veribase.com).");
            if (string.IsNullOrWhiteSpace(model.UserId))
                errors.Add("Kullanıcı adı boş bırakılamaz.");
            if (string.IsNullOrWhiteSpace(model.Password))
                errors.Add("Şifre boş bırakılamaz.");
            return errors;
        }
        [HttpPost]
        public async Task<IActionResult> SaveBulutERP(BulutERPSettings model)
        {
            var existing = await _bulutErpService.GetSettingsAsync();
            if (existing.Success && existing.Settings != null)
            {
                if (string.IsNullOrWhiteSpace(model.ClientId))
                    model.ClientId = existing.Settings.ClientId;
                if (string.IsNullOrWhiteSpace(model.ClientSecret))
                    model.ClientSecret = existing.Settings.ClientSecret;
                if (string.IsNullOrWhiteSpace(model.Password))
                    model.Password = existing.Settings.Password;
            }
            var validationErrors = ValidateBulutERP(model);
            if (validationErrors.Count > 0)
            {
                string combined = string.Join(" | ", validationErrors);
                await _logService.LogWarningAsync(nameof(SettingsController),
                    $"Bulut ERP ayarları KAYDEDİLMEDİ (validasyon hatası): {combined}");
                TempData["ErrorMessage"] = combined;
                return RedirectToAction(nameof(Index));
            }
            await _logService.LogInfoAsync(nameof(SettingsController), "Bulut ERP ayarları kaydetme denemesi başladı - bağlantı test ediliyor");
            var testResult = await _bulutErpService.TestSettingsAsync(model);
            if (!testResult.Success)
            {
                await _logService.LogWarningAsync(nameof(SettingsController),
                    $"Bulut ERP ayarları KAYDEDİLMEDİ (test başarısız): {testResult.ErrorMessage}");
                TempData["ErrorMessage"] = $"Bağlantı testi başarısız, ayarlar kaydedilmedi: {testResult.ErrorMessage}";
                return RedirectToAction(nameof(Index));
            }
            var saveResult = await _bulutErpService.SaveSettingsAsync(model);
            TempData[saveResult.Success ? "SuccessMessage" : "ErrorMessage"] =
                saveResult.Success
                    ? "Bağlantı başarılı, Bulut ERP ayarları kaydedildi."
                    : $"Test başarılıydı ama kayıt sırasında hata oluştu: {saveResult.ErrorMessage}";

            return RedirectToAction(nameof(Index));
        }
        [HttpPost]
        public async Task<IActionResult> TestBulutERP()
        {
            var result = await _bulutErpService.TestConnectionAsync();
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] =
                result.Success ? "Bulut ERP bağlantı testi başarılı!" : $"Bağlantı testi başarısız: {result.ErrorMessage}";
            return RedirectToAction(nameof(Index));
        }
        [HttpPost]
        public async Task<IActionResult> SaveVeribase(VeribaseSettings model)
        {
            var existing = await _veribaseService.GetSettingsAsync();
            if (existing.Success && existing.Settings != null && string.IsNullOrWhiteSpace(model.Password))
            {
                model.Password = existing.Settings.Password;
            }
            var validationErrors = ValidateVeribase(model);
            if (validationErrors.Count > 0)
            {
                string combined = string.Join(" | ", validationErrors);
                await _logService.LogWarningAsync(nameof(SettingsController),
                    $"Veribase ayarları KAYDEDİLMEDİ (validasyon hatası): {combined}");
                TempData["ErrorMessage"] = combined;
                return RedirectToAction(nameof(Index));
            }
            await _logService.LogInfoAsync(nameof(SettingsController), "Veribase ayarları kaydetme denemesi başladı - bağlantı test ediliyor");
            var testResult = await _veribaseService.TestSettingsAsync(model);
            if (!testResult.Success)
            {
                await _logService.LogWarningAsync(nameof(SettingsController),
                    $"Veribase ayarları KAYDEDİLMEDİ (test başarısız): {testResult.ErrorMessage}");
                TempData["ErrorMessage"] = $"Bağlantı testi başarısız, ayarlar kaydedilmedi: {testResult.ErrorMessage}";
                return RedirectToAction(nameof(Index));
            }
            var saveResult = await _veribaseService.SaveSettingsAsync(model);
            TempData[saveResult.Success ? "SuccessMessage" : "ErrorMessage"] =
                saveResult.Success
                    ? "Bağlantı başarılı, Veribase ayarları kaydedildi."
                    : $"Test başarılıydı ama kayıt sırasında hata oluştu: {saveResult.ErrorMessage}";
            return RedirectToAction(nameof(Index));
        }
    }
}