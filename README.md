# ALL In One — Images & Doc Tools

<p align="center">
  <strong>Unified ASP.NET Core 8.0 MVC Image &amp; Document Toolkit</strong><br />
  Built for students, job applicants, and administrative workflows — fast, privacy-first, and browser-ready.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-8.0%20MVC-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 8.0 MVC" />
  <img src="https://img.shields.io/badge/C%23-12-239120?style=flat-square&logo=csharp&logoColor=white" alt="C# 12" />
  <img src="https://img.shields.io/badge/ImageSharp-3.1.12-7C3AED?style=flat-square" alt="SixLabors.ImageSharp" />
  <img src="https://img.shields.io/badge/ONNX%20Runtime-1.32.0-005CED?style=flat-square" alt="OnnxRuntime" />
  <img src="https://img.shields.io/badge/Hosting-Windows%20IIS-0078D6?style=flat-square" alt="Windows IIS" />
</p>

---

## Overview

**ALL In One: Images &amp; Doc Tools** is a full-stack **ASP.NET Core 8.0 MVC** web application designed to eliminate everyday file-formatting friction across college **Enterprise Resource Planning (ERP)** portals, recruitment applications, and scholarship submissions.

Students uploading photographs to college ERP portals frequently face rejections due to strict dimension (`35 × 45 mm`), pixel density (`300 DPI` / `600 DPI`), and file-size (`1 MB – 5 MB`) requirements. Similarly, applicants submitting supporting documents to government and institutional portals often need to compress PDFs and Word files below strict thresholds (such as `500 KB` or `1 MB`) without losing readability. Instead of juggling separate ad-heavy tools, **ALL In One** brings **12+ image and document utilities** together under one clean interface.

- **Live Production URL:** [https://allinoneimagetools.runasp.net](https://allinoneimagetools.runasp.net)
- **Support Email:** `allinoneteam00@gmail.com`

---

## Key Features &amp; Tools

### 1. Image &amp; Photo Utilities
- **College ERP Profile Photo Formatter:** Automated centered aspect-ratio cropping to **35 × 45 mm** (`413 × 531 px` at 300 DPI or `827 × 1063 px` at 600 DPI), physical DPI metadata injection, and file-size calibration within **1 MB – 5 MB** (`50 MB` upload cap).
- **AI Background Remover:** Local neural foreground-background segmentation powered by **Microsoft.ML.OnnxRuntime** (`u2netp.onnx`), supporting transparent PNG or custom solid-color backgrounds without external paid APIs.
- **Target-KB Image Resizer &amp; Compressor:** Resize images by custom pixel dimensions or percentage and compress to exact target KB/MB sizes using **SixLabors.ImageSharp**.
- **Multi-Image to PDF Builder:** Drag-and-drop multiple images with an interactive numbered preview grid (`#1`, `#2`, ...), individual item removal, **Add More** support, and A4 or Original page sizing (`100 MB` cap).

### 2. Document Converters (Bi-Directional)
- **Word ↔ PDF:** Convert `.doc` / `.docx` documents to PDF and extract PDF pages back into editable `.docx` files.
- **Excel ↔ PDF:** Convert `.xls` / `.xlsx` spreadsheets to PDF and PDF tables to Excel workbooks using **ClosedXML** and **PdfPig**.
- **PowerPoint ↔ PDF:** Convert `.ppt` / `.pptx` presentations to PDF and PDF slides back to PowerPoint decks.
- **PDF → Images:** Render PDF pages into high-resolution JPG/PNG images bundled as a downloadable ZIP archive via **PDFtoImage**.

### 3. Document Compressors &amp; Optimizers
- **PDF Size Compressor:** Quality and raster downsampling convergence to shrink PDFs (`100 MB` cap) to target KB/MB limits while preserving legibility.
- **Word (`.docx`) Compressor:** Optimizes embedded media streams inside OpenXML packages to reduce `.docx` file size (`50 MB` cap).

### 4. Privacy-First Architecture &amp; Dual-Tier Access
- **Zero-Input-Storage Stream Pipeline:** Uploaded files are read directly in server RAM (`OpenReadStream()`) rather than saved permanently to an upload archive.
- **30-Minute Ephemeral Output Cleanup:** Generated outputs are stored under randomized 32-character GUIDs in `App_Data/converted/` and automatically purged after **30 minutes**.
- **Magic-Byte File Signature Validation:** Inspects binary file headers (`JPEG`, `PNG`, `WEBP`, `PDF`, `ZIP/OOXML`) before processing to block spoofed or invalid uploads.
- **1X Free &amp; 2X High-Quality Tiers:**
  - **1X Standard Quality:** Instant, registration-free downloads across tools.
  - **2X High Quality (`300 / 600 DPI`):** Unlocked via **Google OAuth 2.0** sign-in or Email/Password registration with **6-digit encrypted OTP** password recovery and branded **MailKit** HTML emails.
- **Adaptive Light &amp; Dark UI:** Responsive purple-indigo theme with theme-aware hero banners and a mobile navigation drawer.

---

## Tech Stack

| Layer | Technologies |
| :--- | :--- |
| **Backend Framework** | ASP.NET Core 8.0 MVC, C# 12, Razor Views |
| **Image &amp; AI Processing** | `SixLabors.ImageSharp` (3.1.12), `Microsoft.ML.OnnxRuntime` (1.32.0 / U2-Net) |
| **PDF &amp; Office Processing** | `PdfSharpCore`, `PdfPig`, `PDFtoImage`, `DocumentFormat.OpenXml`, `ClosedXML` |
| **Database &amp; Persistence** | Entity Framework Core 8.0 (`Npgsql.EntityFrameworkCore.PostgreSQL` + `Sqlite` fallback) |
| **Authentication &amp; Security** | ASP.NET Core Identity, Google OAuth 2.0, `DataProtection` FileSystem Keys, Magic-Byte Validator |
| **Email &amp; Notifications** | `MailKit` &amp; `MimeKit` (SMTP with inline CID logo HTML templates) |
| **Frontend &amp; Hosting** | HTML5, CSS3 Custom Theme Tokens, Vanilla JS (Fetch API), Windows IIS (`runasp.net`) |

---

## Project Structure

```text
AllInOne/
├── Controllers/
│   ├── AccountController.cs       # Login, Register, Google OAuth 2.0, Profile & 6-digit OTP reset
│   ├── BgRemoveController.cs      # AI Background Removal endpoints
│   ├── ConvertController.cs       # Word <-> PDF conversion endpoints
│   ├── DownloadController.cs      # 1X / 2X gated file download handler
│   ├── ErpImageController.cs      # 35x45 mm College ERP Photo Formatter
│   ├── ExcelPdfController.cs      # Excel <-> PDF conversion
│   ├── HomeController.cs          # Landing dashboard, Privacy Policy & Terms
│   ├── ImageResizeController.cs   # Image resizing & Target-KB/MB compression
│   ├── ImageToPdfController.cs    # Multi-image to PDF assembly
│   ├── PdfResizeController.cs     # Target-KB/MB PDF compression & percentage scaling
│   ├── PdfToImageController.cs    # PDF page extraction to JPG/PNG/ZIP
│   ├── PptPdfController.cs        # PowerPoint <-> PDF conversion
│   └── WordResizeController.cs    # Word (.docx) optimization
├── Services/                      # Stateless stream-based processing & MailKit email services
├── Models/ & ViewModels/          # EF Core entities, Identity models & request/response DTOs
├── Views/                         # Razor UI templates (_Layout, _ToolForm, Home, Account & tools)
├── App_Data/
│   └── models/u2netp.onnx         # Pre-trained ONNX neural segmentation model
├── wwwroot/                       # Static CSS, light/dark banners, favicon & brand logo
├── Program.cs                     # Middleware pipeline, ForwardedHeaders, OAuth & EF Core setup
└── AllInOne.csproj                # .NET 8.0 project configuration & NuGet dependencies
```

---

## Getting Started (Local Development)

### Prerequisites
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Optional (for legacy `.doc` / office conversions depending on environment): LibreOffice / Ghostscript

### Run Locally
```bash
# 1. Clone the repository
git clone [https://github.com/](https://github.com/)<your-username>/AllInOne.git
cd AllInOne

# 2. Restore NuGet packages
dotnet restore

# 3. Run the ASP.NET Core application
dotnet run
```

---

## Support &amp; Feedback

For questions, bug reports, or feature requests, reach out at **`allinoneteam00@gmail.com`** or visit **[allinoneimagetools.runasp.net](https://allinoneimagetools.runasp.net)**.
