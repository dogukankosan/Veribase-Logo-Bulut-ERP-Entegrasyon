# 📦 VeriBaseLogoEntegre

![License](https://img.shields.io/badge/license-MIT-blue)
![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet)
![Status](https://img.shields.io/badge/status-production-success)

<img width="1462" height="734" alt="veribase" src="https://github.com/user-attachments/assets/1f42e51f-8de2-4e88-a795-a962977af27b" />


> **VeriBaseLogoEntegre**, Veribase API'sinden gelen eczane siparişlerini otomatik olarak **Logo Bulut ERP**'ye Satış Siparişi olarak aktaran, web tabanlı yönetim paneli + arka planda 7/24 çalışan Windows Servisi'nden oluşan bir entegrasyon çözümüdür.

---

## 🚀 Özellikler

- 🔐 Şifreli bağlantı bilgileri (AES-256) — Veribase ve Logo Bulut ERP kimlik bilgileri veritabanında düz metin tutulmaz
- 🔑 Cookie tabanlı kullanıcı girişi (PBKDF2 hash + salt, brute-force koruması, CSRF koruması)
- ⚙️ **Test Et ve Kaydet** — bağlantı ayarları önce canlı olarak doğrulanmadan veritabanına yazılmaz
- 🔄 Arka planda çalışan **Windows Service** — Veribase'den periyodik sipariş çekimi, yapılandırılabilir aralık (`appsettings.json`)
- 📦 Otomatik cari eşleştirme (GLN kodu üzerinden), depo filtreleme, mükerrer aktarım koruması
- 🎁 Promosyon/mal fazlası desteği — Logo REST API'sinin desteklemediği promosyon satırları, toplam tutar bozulmadan fiyata gömülüp kalıcı satır notuyla (`description2`) işaretlenir
- 💸 Yüzdesel indirim desteği (`discount_rate`)
- 🔁 **Reconciliation** — Logo'dan elle silinen siparişler otomatik tespit edilip yeniden kuyruğa alınır
- 📊 Excel'e aktarım (.xlsx) — cari raporları, loglar, sipariş aktarım tablosu
- 🗂 Detaylı loglama — her adım (başarı/hata/uyarı) veritabanına düşer, filtrelenebilir, tekil/toplu silinebilir
- 📱 Responsive arayüz — mobil ve masaüstünde kullanılabilir
- 🚫 404/500 için markalı hata sayfaları

---

## 🗂 Proje Yapısı

```
VeriBaseLogoEntegre/
├── VeriBaseLogoEntegre/            # Web UI (ASP.NET Core MVC)
│   ├── Controllers/                 # Settings, Siparis, Home, Account
│   ├── Services/                    # Encryption, Log, BulutERP, Veribase, SiparisAktarim
│   ├── Views/                       # Razor sayfaları (Bootstrap + SweetAlert2)
│   └── Program.cs
│
├── VeriBaseLogoEntegreService/      # Windows Service (Worker)
│   ├── Services/
│   │   ├── VeribaseOrderService.cs  # Veribase'den sipariş çekme (pencereli sorgu)
│   │   ├── LogoOrderService.cs      # Logo salesOrder REST create/reconcile
│   │   └── OrderSyncService.cs      # Orkestrasyon: çek → eşleştir → aktar → doğrula
│   ├── SyncWorker.cs                # BackgroundService döngüsü
│   └── Program.cs
│
└── Database/
    └── schema.sql                   # BulutERPSettings, VeribaseSettings, Logs,
                                      # SiparisAktarimlari, SyncState, Users
```

---

## 🛠️ Kurulum & Çalıştırma

1. **Veritabanını hazırla:**
   ```sql
   -- Database/schema.sql dosyasını MSSQL Server'da çalıştır
   ```

2. **Bağlantı bilgilerini ayarla** (her iki projede de **birebir aynı** olmalı):
   ```json
   // appsettings.json
   {
     "ConnectionStrings": { "DefaultConnection": "Server=.;Database=VeriBaseEntegrasyon;..." },
     "Encryption": { "Key": "...", "IV": "..." },
     "LogoCloud": { "TokenUrl": "https://idm.logo.cloud/legacy/sts/api/oauth/token" },
     "Sync": { "IntervalMinutes": 30, "WindowDays": 7 }
   }
   ```

3. **Web UI'yi çalıştır:**
   ```bash
   cd VeriBaseLogoEntegre
   dotnet run
   ```
   İlk açılışta `LOGO` / `admin` ile giriş yap (canlıda şifreyi değiştir), **Ayarlar** sayfasından Veribase ve Bulut ERP bilgilerini doldurup **Test Et ve Kaydet**.

4. **Senkron servisini çalıştır (veya Windows Service olarak kur):**
   ```bash
   cd VeriBaseLogoEntegreService
   dotnet run
   # veya:
   dotnet publish -c Release -o C:\Servisler\Sync
   sc.exe create "VeriBaseLogoEntegreSync" binPath= "C:\Servisler\Sync\VeriBaseLogoEntegreService.exe" start= auto
   sc.exe start "VeriBaseLogoEntegreSync"
   ```

---

## ⚡ Kullanım Senaryosu

1. **Ayarlar** sayfasından Veribase ve Logo Bulut ERP bağlantısını doldur, kaydet.
2. Arka plan servisi belirlenen aralıkla (`IntervalMinutes`) otomatik çalışmaya başlar.
3. Veribase'den çekilen her onaylı sipariş, hedef depo (`store_code`) kontrolünden geçip Logo'ya Satış Siparişi olarak gönderilir.
4. **Siparişler** sayfasından hangi siparişin aktarıldığını, bekleyeni, hata alanı tek ekranda görebilir; hatalı olanı **Tekrar Dene** ile elle yeniden kuyruğa alabilirsin.
5. **Loglar** sayfasından tüm sistemin nabzını (başarı/hata/uyarı) filtreli şekilde takip edebilir, Excel'e aktarabilirsin.

---


## 🤝 Katkı

Katkı sağlamak için projeyi forklayabilir ve pull request gönderebilirsiniz.

---

## 📄 Lisans

MIT License

---

## 📬 İletişim

- 👨‍💻 Geliştirici: [@dogukankosan](https://github.com/dogukankosan)
- 🐞 Sorun/öneri: Issues sekmesi

---

<p align="center">
  <img src="https://img.shields.io/badge/.NET-8-512BD4?logo=dotnet" alt="dotnet" />
  <img src="https://img.shields.io/badge/ASP.NET%20Core-MVC-blue" alt="aspnet" />
  <img src="https://img.shields.io/badge/MSSQL-Server-CC2927?logo=microsoftsqlserver&logoColor=white" alt="mssql" />
  <img src="https://img.shields.io/badge/Dapper-ORM-orange" alt="dapper" />
</p>
