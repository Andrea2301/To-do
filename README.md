# DoItNow

**A local-first workspace for developers: tasks, code notes, an encrypted secrets vault
and on-device AI. Built with WPF and .NET 8.**

DoItNow puts the things a developer reaches for all day in one window: a daily planner, a
syntax-highlighted code notes editor, an AES-256-GCM vault for API keys, `.env` values and
AWS credentials, offline document conversion, and a hybrid AI assistant that can run
entirely on your machine. Local profiles, nine themes, a compact desktop widget, SQLite
persistence, no account required.

<p>
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white">
  <img alt="WPF" src="https://img.shields.io/badge/UI-WPF-0C54C2?logo=windows&logoColor=white">
  <img alt="MVVM" src="https://img.shields.io/badge/Pattern-MVVM-CCF658?logoColor=black">
  <img alt="SQLite" src="https://img.shields.io/badge/Data-SQLite%20%2B%20EF%20Core-003B57?logo=sqlite&logoColor=white">
  <img alt="AI" src="https://img.shields.io/badge/AI-Ollama%20%7C%20Groq-7C6BFF">
</p>

---

## Why DoItNow

Developers rarely lose time to a missing kanban board. They lose it to context switching:
the ticket lives in one app, the snippet in another, the API key in a `.env` file, the
spec in a PDF, and the assistant in a browser tab that ships your code to someone else's
server.

DoItNow collapses that loop into a single local-first desktop app:

- **Plan the day, not the backlog** — a real calendar, a tight agenda and quick filters
  instead of weeks of grooming.
- **Keep the day in sight** — a compact desktop widget shows the clock, progress, counters
  and the next five tasks without opening the main window.
- **Keep code notes where the code is** — syntax highlighting for eight languages and
  export to real source files.
- **Keep secrets out of `.env` files and chat logs** — an encrypted vault that imports
  `.env` files and AWS credentials and stores credential files as encrypted attachments.
- **Turn specs into tasks** — drop a PDF, Word or Markdown file and let the assistant
  extract actionable items, offline if you prefer.
- **Run AI on proprietary code** — local Ollama inference by default, Groq Cloud as an
  optional fallback.

It is also a complete desktop engineering showcase: MVVM, dependency-light services,
local SQLite persistence, a semantic theming system, and reproducible demo data for
screenshots.

---

## Built for developer workflows

| You are… | DoItNow gives you… |
| --- | --- |
| Planning a sprint day | Dashboard calendar, daily agenda and quick filters — no backlog grooming |
| Reading a spec or issue export | Document mode extracts tasks from PDF, Word, Markdown or plain text |
| Jotting a snippet | Code notes with highlighting for C#, JSON, SQL, JS, Python, PowerShell, XML and Markdown |
| Rotating credentials | Encrypted vault with AWS CSV/INI import, `.env` import, encrypted attachments and encrypted backups to a synced folder or Google Drive |
| Working on proprietary code | Local Ollama inference — prompts and code never leave the machine |
| Sharing a PC | Local profiles with optional password and separate databases |

---

## Highlights

- **Encrypted key vault** — store API keys, tokens, connection strings and passwords
  protected with AES-256-GCM. Import `.env` files and AWS credentials, or use the optional
  master password (PBKDF2-SHA256) / transparent Windows DPAPI protection; secrets stay
  masked until you reveal them.
- **Code notes with real highlighting** — an AvalonEdit-powered editor with line
  numbers, syntax highlighting for C#, JSON, SQL, JavaScript, Python, PowerShell, XML
  and Markdown, clipboard-aware pasting and file export.
- **Hybrid AI workspace** — local [Ollama](https://ollama.com) inference with automatic
  fallback to [Groq Cloud](https://console.groq.com), in one place: a conversational
  assistant and a document mode that turns notes or text files into actionable tasks.
- **Offline document conversion** — convert PDF, Word, Excel, CSV, JSON, Markdown and
  plain text entirely on your machine across 26 routes: tabular data to XLSX or real Word
  tables, TXT/Markdown to DOCX, and PDF to text, Markdown or Word (text content, not
  layout). Inspect each file, choose PDF page ranges, Excel sheets and CSV delimiters or
  encodings before converting. Batch queue, drag and drop, live preview and a configurable
  destination folder. No uploads, no accounts, no third-party services.
- **Local profiles with optional password** — a sign-in screen keeps separate workspaces
  on the same machine. Each profile owns its database, settings, chat history and vault;
  the password is stored only as a PBKDF2-SHA256 verifier. The first profile adopts any
  database created by older versions, with no manual migration.
- **Live dashboard** — greeting, real today/week dates, pending/completed metrics and
  an animated progress bar driven by the database.
- **Desktop widget** — a frameless panel with the clock, today's progress ring and real
  counters (done today, in progress, due today), the next five tasks with due-date pills
  and one-line quick add. Drag it anywhere, pin it above other windows and switch it
  between its own light and dark violet palette, independent of the app theme.
- **Task management** — create, edit, complete, delete, search and filter by category
  and priority, with toast feedback and an inline creation form.
- **Calendar & agenda** — a fully working WPF `CalendarItem` template (`PART_MonthView`
  / `PART_YearView`) with per-day task filtering, integrated into the dashboard.
- **Portable and cloud encrypted backup** — export the vault to a password-protected
  `.ditvault` file, or keep the newest five copies in a synchronized folder (OneDrive,
  Dropbox, desktop Drive) or your own Google Drive. No DoItNow account and no plaintext
  in the cloud.
- **Nine selectable themes** — Claro, Oscuro, Sepia, Medianoche, Océano, Nord, Rosé,
  Cinnamoroll and Alto contraste. Semantic brush tokens are swapped at runtime and persisted across
  sessions, with startup CLI override support.
- **Bilingual UI (Spanish/English)** — switch the entire interface between Spanish and
  English from Settings. The choice is stored per machine so the sign-in screen is already
  translated, and `--lang=en` / `--lang=es` forces a language at launch.
- **Micro-interactions** — section transitions, hover-lift cards, animated toasts,
  a window entrance animation and a theme-aware startup veil that never delays loading.
- **Desktop details** — a multi-size app icon for the executable, window and taskbar;
  borderless chrome with custom window controls; window bounds restored on launch.
- **Session restore** — reopens the last visited module (including the AI Chat/Documents
  sub-mode) and restores the window size, position and maximized state on launch.
- **Local-first** — all data lives in a local SQLite database; no cloud account required.
- **Portfolio-ready demo mode** — one flag loads curated tasks and a sample AI
  conversation, so screenshots are always reproducible.

---

## Feature tour

### Profiles and sign-in

DoItNow opens on a local profile screen. Profiles are not cloud accounts: they are
workspaces stored on this machine, designed for shared computers and for keeping contexts
separate (personal, work, demos).

- Each profile has its own SQLite database, theme, settings, chat history and vault.
  Deleting a profile deletes its folder, including the encrypted vault key.
- Password protection is optional. When set, the app derives a PBKDF2-SHA256 verifier
  (210,000 iterations, per-profile salt) and never stores the password itself.
- The password locks the app UI. It does **not** encrypt the whole database (tasks, notes
  and chat remain readable on disk). Vault entries and attachments are separately
  encrypted, as described below.
- Creating the first profile moves a pre-existing `%LOCALAPPDATA%\DoItNow\doitnow.db`
  into that profile's folder, so an upgrade never loses data.
- The rail's sign-out button returns to the profile screen; the profile's window bounds
  and last section are saved before the session is closed.

### Language

The interface is fully bilingual. **Settings → Apariencia / Appearance** includes a
language selector that applies immediately: labels, dialogs, toasts, validation messages
and status text switch without restarting. Spanish is the default; the preference is
stored in `%LOCALAPPDATA%\DoItNow\profiles.json` (shared by all profiles) so the sign-in
screen is translated before any database opens. Pass `--lang=en` or `--lang=es` to
override it for a single launch.

### Code notes

A dedicated code editor replaces the Windows notepad for snippets and technical notes.
It keeps line numbers, highlights syntax per language, tracks unsaved changes, and
exports real source files with the right extension. Everything is stored locally, so it
works completely offline.

### Encrypted key vault

Store API keys, tokens, connection strings and passwords in an encrypted vault. Secrets
are never shown in plain text by default and are only decrypted in memory when the vault
is unlocked.

- **Transparent mode** — on first launch the vault is protected by a random key wrapped
  with Windows DPAPI (bound to the current Windows user). No password to remember.
- **Master password mode** — derive the key with PBKDF2-SHA256 and unlock every entry
  with a single password. Changing the password re-encrypts the whole vault.
- **Encrypted export/import** — move the vault between machines with a `.ditvault` file
  protected by its own password.
- **Encrypted attachments** — attach credential files, certificates or JSON keys to any
  entry. They are encrypted with the same AES-GCM key, capped at 10 MB per file and
  included in `.ditvault` backups.
- **AWS credentials import** — read an IAM access-key CSV export or an `~/.aws/credentials`
  (INI) file, create or update the matching entries, and keep the original file attached.
- **`.env` import** — read a dotenv file, create one encrypted entry per key, update
  entries with the same name instead of duplicating them, and keep the original file
  attached. Supports comments, `export`, quotes and inline comments.
- **Encrypted vault backups** — write the password-protected `.ditvault` to a synchronized
  folder (OneDrive, Dropbox, desktop Drive) or to an app-private Google Drive folder, keep
  the newest five backups and restore any of them with its backup password.

### Vault backups

Open the vault and click **🗄 Respaldos**. Every backup is encrypted with a password you
choose right before it leaves the app; that password is never stored, so the destination
only ever holds ciphertext.

- **Synchronized folder (default)** — DoItNow writes `doitnow-vault-<timestamp>.ditvault`
  into a folder you pick. It suggests `OneDrive\DoItNow\Backups` when OneDrive is present
  and falls back to `Documents\DoItNow\Backups`. Your OneDrive, Dropbox or desktop Drive
  client uploads the file on its own: no account, token or OAuth client required.
- **Automatic retention** — after a successful backup the newest five files are kept and
  older ones are removed.
- **Restore in place** — pick any backup from the list and enter its password. Entries with
  the same name are updated; the rest of the vault is preserved.
- **Same portable format** — `.ditvault` files created here are identical to **Exportar**,
  so a backup can also be imported by hand on another machine.

#### Google Drive (optional)

Drive is a second destination in the same window (**Respaldos → Google Drive**). It needs
your own free OAuth client, so use it only if you can create one.

- **OAuth 2.0, no shared passwords** — sign in through the browser with Authorization Code
  + PKCE and a loopback redirect (`http://127.0.0.1:<port>`). DoItNow never sees your
  Google password.
- **App-private folder** — backups live in the hidden `appDataFolder` (`drive.appdata`
  scope). The app can only read files it created, never the rest of your Drive.
- **Encrypted before upload** — each backup is exported as a password-protected
  `.ditvault` and uploaded as opaque bytes. Drive stores ciphertext only.
- **Separate backup password** — DoItNow asks for a password when you back up or restore.
  It is never stored, so a compromised Google account still cannot read the vault.
- **DPAPI-protected tokens** — the OAuth client secret and refresh token are encrypted with
  Windows DPAPI for the current user and stored in the local settings table. Access tokens
  stay in memory and are refreshed automatically.

#### Google Drive setup

DoItNow ships without Google credentials; use your own free OAuth client:

1. Open the [Google Cloud Console](https://console.cloud.google.com/apis/credentials) and
   create or pick a project.
2. Enable the **Google Drive API** under *APIs & Services → Library*.
3. Configure the OAuth consent screen as **External**, add your Google account as a test
   user and keep the app in *Testing*. Personal use does not require verification.
4. Create credentials → **OAuth client ID** → application type **Desktop app**.
5. In DoItNow open the vault, click **🗄 Respaldos → Google Drive**, paste the client ID
   and client secret, save, then click **Conectar cuenta** and approve access in the browser.

The refresh token is bound to that OAuth client. Changing the client ID disconnects the
account and asks you to authorize again.

### Command center

The dashboard is the single planning hub: a real month calendar, the daily agenda, quick
filters, a plan board and the next pending tasks. The week strip is generated from the
selected date — no hardcoded labels — and clicking a day updates the agenda, the plan
board and the header instantly. There is no separate calendar module to duplicate this
work.

### Desktop widget

Open it from **Settings → Desktop widget → Open now**, with `--widget`, or
automatically at startup. It is a separate frameless window that reads the same database:

- **Real state only** — the ring shows pending tasks, the arc shows today's completion,
  and the three cards count tasks completed today, in progress and due today. The due-today
  dot disappears when the count is zero.
- **Next five tasks** — overdue first, each with a priority bar and a soft due-date pill
  (Vencida, Hoy, Mañana or weekday). Click the circle to complete a task.
- **Quick add** — type a title and press Enter or the plus button; the task is saved
  immediately with the default state and priority.
- **Its own palette** — dark and light violet variants, toggled from the widget and stored
  independently of the nine application themes.
- **Placement and pinning** — drag it anywhere; position and pin state are remembered per
  profile. The pin button keeps it above other windows, and the footer opens the main
  window or Settings.

Every number comes from the database: there are no placeholder metrics, no telemetry and
no network calls. If there is nothing pending, the widget simply shows an empty state.

### Task management

A state-based Kanban board is the default view, with a `Board | Cards` switch that keeps the
compact card grid one click away. Columns follow the task state — Pending, In progress and
Completed — each with a live count, a per-column add button and start/pause actions on the
cards. Drag a card onto another column to change its state; the destination highlights while
dragging and the change is persisted immediately. Overdue tasks stay in Pending with a red
badge instead of a separate column. Search and the category filter narrow both views, while
every action updates the dashboard metrics and raises a toast in real time.

### AI workspace

One module with two modes, switched from a segmented control at the top:

- **Chat** — the assistant prefers a local Ollama model and falls back to Groq Cloud when
  the local server is unavailable. Responses are stored per conversation in SQLite. A `?`
  button in the chat header (and a link in Settings) opens a step-by-step setup guide that
  explains how to create a free Groq key or install Ollama locally, where to paste the key
  and how to troubleshoot a disconnected provider.
- **Documents** — two tools in one place:
  - **Convert** — turn PDF, Word, Excel, CSV, JSON, Markdown and plain text into other
    formats without leaving your machine. The catalog covers 26 routes: tabular data to
    XLSX or real Word tables, TXT/Markdown to DOCX, and PDF to TXT/MD/DOCX. PDF → DOCX
    keeps the extracted text, not the original layout; scanned PDFs are flagged because
    they need OCR. The inspector shows size, pages, sheets, table dimensions and encoding,
    and lets you pick a PDF page range, an Excel sheet, or a CSV input delimiter and encoding
    (auto, comma, semicolon, tab or pipe; UTF-8, UTF-16 LE or Windows-1252) before
    converting. The XLSX and DOCX writers use OpenXML, the same library that reads Word and
    Excel. Queue several files, drag and drop them, preview the result and choose the
    destination folder. Nothing is uploaded.
  - **Extract tasks** — load a text-like document, preview it, and ask the active AI
    provider to extract tasks or summarize its content.

### Settings

Configure the theme, AI provider, endpoints, models and API key (masked by default), open
the database folder, load curated demo data, or control the desktop widget (open it now
and show it at startup).

### Themes

Nine palettes are available: Claro, Oscuro, Sepia, Medianoche, Océano, Nord, Rosé,
Cinnamoroll and Alto contraste. Switch them from the top bar or from **Settings → Apariencia**, where
every option shows a live color preview. The choice is applied instantly and persisted
without a restart.

---

## Tech stack

| Layer | Technology |
| --- | --- |
| Runtime | .NET 8 (`net8.0-windows`) |
| UI | WPF / XAML |
| Presentation | MVVM with `CommunityToolkit.Mvvm` |
| Persistence | SQLite + EF Core 9 |
| Editor | AvalonEdit (syntax highlighting, line numbers) |
| Security | AES-256-GCM + PBKDF2-SHA256, Windows DPAPI |
| Cloud backup | Synchronized folder, plus optional Google Drive v3 API (`drive.appdata`) with OAuth 2.0 + PKCE |
| Identity | Local profiles with optional PBKDF2 password verifier |
| AI | Ollama (local) + Groq Cloud (OpenAI-compatible API) |
| Icons | FontAwesome.WPF / FontAwesome.Sharp |
| Theming | Custom semantic resource dictionaries with runtime swap |
| Testing | xUnit, Microsoft.NET.Test.Sdk (CI on Windows) |

---

## Architecture

```mermaid
flowchart LR
    V[WPF Views / XAML] --> VM[ViewModels]
    VM --> S[Services]
    S --> DB[(SQLite + EF Core)]
    S --> AI[Ollama / Groq]
    S --> C[Crypto / DPAPI]
    S --> T[ThemeService]
    S --> N[ToastService]
    V -. DynamicResource .-> T
    VM -. notifications .-> N
```

The app follows a classic MVVM split:

- **Views** (`MainWindow.xaml`, `Views/*.xaml`) contain layout and animation only.
- **ViewModels** orchestrate navigation, filtering, commands and state.
- **Services** own persistence (`TaskService`, `SettingsService`, `NoteService`),
  AI (`OllamaService`, `ChatService`), security (`CryptoService`, `VaultService`),
  profiles (`ProfileService`, `AppSession`) and
  cross-cutting concerns (`ThemeService`, `ToastService`, `SyntaxHighlightingService`).
- **Models** are plain data objects; EF Core maps them in `Data/AppDbContext.cs`.

### Project structure

```text
DoItNow/
├─ DoItNow/
│  ├─ App.xaml / App.xaml.cs        # Startup, session/login orchestration, error handling
│  ├─ MainWindow.xaml(.cs)          # Shell, navigation, toasts, window chrome
│  ├─ Views/                        # Login, Tasks, Notes, Vault, AI workspace, Settings
│  ├─ ViewModels/                   # Main + per-module view models
│  ├─ Models/                       # Task, SubTask, Chat, Settings, VaultEntry, VaultAttachment, CodeNote, AppProfile, VaultBackupFile
│  ├─ Services/                     # Task, Notes, Vault, Crypto, AWS/.env importers, Profiles, AI, Theme, Dialog, Toast
│  ├─ Services/Backup/              # Shared backup orchestration (BackupService) + folder and store contracts
│  ├─ Services/Drive/               # Google OAuth (PKCE), Drive client, DPAPI token storage
│  ├─ Controls/                     # CodeEditor (AvalonEdit host with theme-aware colors)
│  ├─ Converters/                   # Theme-aware value converters
│  ├─ Data/                         # EF Core DbContext + initialization
│  ├─ Assets/DoItNow.ico            # Multi-size app icon (exe, window, taskbar)
│  └─ Styles/
│     ├─ Themes/LightTheme.xaml     # Semantic palette: Claro
│     ├─ Themes/DarkTheme.xaml      # Semantic palette: Oscuro
│     ├─ Themes/SepiaTheme.xaml     # Semantic palette: Sepia
│     ├─ Themes/MidnightTheme.xaml  # Semantic palette: Medianoche
│     ├─ Themes/OceanTheme.xaml     # Semantic palette: Océano
│     ├─ Themes/NordTheme.xaml      # Semantic palette: Nord
│     ├─ Themes/RoseTheme.xaml      # Semantic palette: Rosé
│     ├─ Themes/CinnamorollTheme.xaml   # Semantic palette: Cinnamoroll
│     ├─ Themes/HighContrastTheme.xaml  # Semantic palette: Alto contraste
│     ├─ ButtonStyle.xaml           # Buttons, combo boxes, inputs
│     └─ CalendarStyles.xaml        # Custom WPF calendar template
├─ DoItNow.Tests/                   # xUnit suite: crypto, vault, profiles, AWS/.env parsers, backup stores, Drive auth/client
├─ docs/screenshots/                # Selected portfolio screenshots
└─ DoItNow.sln
```

---

## Getting started

### Requirements

- Windows 10 or newer
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Optional: [Ollama](https://ollama.com) for fully local AI
- Optional: a free [Groq API key](https://console.groq.com) for cloud fallback

### Build & run

```powershell
git clone https://github.com/your-username/DoItNow.git
cd DoItNow
dotnet restore DoItNow/DoItNow.csproj
dotnet build DoItNow/DoItNow.csproj
dotnet run --project DoItNow/DoItNow.csproj
```

Or open `DoItNow.sln` in Visual Studio 2022 and press **F5**.

> Building the solution from the CLI is also supported, but add `-m:1`
> (`dotnet build DoItNow.sln -m:1`) to avoid a known WPF temporary-assembly race on
> cold builds.

### First run

1. The app opens on the profile screen. Create a profile (name and, optionally, a
   password of at least 8 characters) and press **Crear y entrar**.
2. Every profile stores its data in its own folder; the vault starts in transparent DPAPI
   mode until you set a vault master password.
3. To switch workspaces, use the sign-out button at the bottom of the left rail. The
   profile screen also lets you change or remove a profile password and delete a profile
   with its data.

If you are upgrading from a version without profiles, the existing
`%LOCALAPPDATA%\DoItNow\doitnow.db` is moved into the first profile you create.

### Tests

The suite covers cryptography, the encrypted vault (entries, attachments, master-password
rotation and encrypted export/import), the AWS credentials parser, the `.env` parser and
vault importer, and the local profile registry (creation, password verification and
rotation, deletion, legacy database migration and registry recovery). Each test runs
against a temporary SQLite database and a temporary profile root, so your real data is
never touched.

```powershell
dotnet test DoItNow.Tests/DoItNow.Tests.csproj
```

CI runs the same command on every push. Pushing a `v*` tag publishes a framework-dependent
Windows build on the Releases page.

### Configuration

Copy the example configuration and add your own values:

```powershell
Copy-Item DoItNow/appsettings.example.json DoItNow/appsettings.json
```

```json
{
  "AiSettings": {
    "Provider": "Auto",
    "OllamaEndpoint": "http://localhost:11434",
    "OllamaModel": "llama3.2",
    "GroqApiKey": "YOUR_GROQ_API_KEY"
  },
  "AppSettings": {
    "Theme": "dark"
  }
}
```

`Provider` accepts `Auto`, `Ollama` or `Groq`. In `Auto` mode the app uses Ollama when
it is reachable and falls back to Groq otherwise. `Theme` accepts a theme id from the
table in [Design system](#design-system); legacy values such as `Claro` and `Oscuro` are
still understood.

> **Security:** `appsettings.json` is git-ignored on purpose. Never commit real API
> keys. The Settings screen masks keys by default and only reveals them on demand.

### Vault security model

The key vault never writes secrets in plain text. Each entry is encrypted with
AES-256-GCM (random 96-bit nonce, 128-bit authentication tag, versioned Base64 blob)
before it reaches SQLite.

| Mode | How the encryption key is protected |
| --- | --- |
| **Windows (default)** | A random 256-bit key is wrapped with DPAPI under the current Windows user. Unlocks automatically on the same account. |
| **Master password** | Key derived with PBKDF2-SHA256 (210,000 iterations, per-vault salt). Only a verifier is stored, never the password or the key. |

Notes:

- The master password is **not recoverable**. Losing it means losing the entries.
- Changing the master password re-encrypts every entry with the new key.
- Removing the master password re-encrypts the vault again and returns to DPAPI mode.
- Attachments use the same key as entries: changing or removing the master password
  re-encrypts every stored file as well.
- `.env` values are stored as regular vault entries (AES-256-GCM) of type `Variable`; the
  source file is attached, encrypted, to the first entry.
- `.ditvault` exports are encrypted with a separate password using the same primitives,
  so backups remain safe when moved through cloud storage or email. Format v2 adds
  attachments; v1 files still import.
- Vault backups write those same `.ditvault` bytes to a folder you choose; a client such
  as OneDrive, Dropbox or desktop Drive syncs them. The folder only sees ciphertext.
- Google Drive backups upload the same bytes to the app's hidden `appDataFolder`. Google
  only sees ciphertext; the backup password never leaves the machine. OAuth tokens are
  stored with DPAPI for the current Windows user.

### Profile password (app lock)

The profile password is a local access barrier, not disk encryption. The app verifies it
with PBKDF2-SHA256 and refuses to open the workspace without it, but tasks, notes and chat
messages remain in a plain SQLite database. The vault is the encrypted store: keep secrets
there. For full at-rest protection, enable BitLocker or an equivalent OS-level solution.

### Database

Each local profile keeps its own SQLite database:

```text
%LOCALAPPDATA%\DoItNow\profiles\<profile-id>\doitnow.db
```

The profile registry (`%LOCALAPPDATA%\DoItNow\profiles.json`) stores only display names,
ids and PBKDF2 password verifiers. Tasks, conversations, code notes and encrypted vault
entries (including their files) stay inside the profile's database.

Delete a profile from the sign-in screen to remove its folder; deleting the database also
deletes the wrapped vault key, so exported backups are the only way to recover entries
afterwards. If `profiles.json` is corrupted, the app rebuilds the list from the profile
folders so the data is not orphaned.

---

## Demo mode (CLI)

Useful for screenshots, demos and quick reviews. The app still opens the profile screen
unless `--profile` can sign in automatically; the other flags apply once a profile is open.

| Flag | Description |
| --- | --- |
| `--profile=<name>` | Signs in directly when that profile exists and has no password (ideal for demos). |
| `--demo` | Loads curated tasks and a sample AI conversation (idempotent). |
| `--theme=<id>` | Overrides the profile theme at startup (`light`, `dark`, `sepia`, `midnight`, `ocean`, `nord`, `rose`, `cinnamoroll`, `contrast`). |
| `--section=dashboard` | Opens the dashboard (calendar, agenda and plan board). |
| `--section=tasks` | Opens task management. |
| `--section=calendar` | Alias of `dashboard`; the calendar lives there. |
| `--section=notes` | Opens code notes. |
| `--section=vault` | Opens the encrypted key vault. |
| `--section=chat` | Opens the AI workspace in Chat mode. |
| `--section=doctools` | Opens the AI workspace in Documents mode. |
| `--section=settings` | Opens settings. |
| `--widget` | Opens the desktop widget alongside the main window. |
| `--widget-theme=dark\|light` | Forces the widget palette for this launch (it still has its own persisted switch). |

Example:

```powershell
dotnet run --project DoItNow/DoItNow.csproj -- --profile=Demo --demo --theme=dark --section=dashboard
```

---

## Design system

The theme is not a filter or an overlay. Every view consumes semantic brushes such as
`SurfaceBrush`, `TextPrimaryBrush` or `AccentBrush` through `DynamicResource`.
`ThemeService` keeps a catalog of theme dictionaries and swaps them at runtime, so the
whole UI updates instantly without touching a single view.

| Id | Name | Mood |
| --- | --- | --- |
| `light` | Claro | Lavender daylight with the signature lime accent |
| `dark` | Oscuro | Deep lavender night with lime highlights |
| `sepia` | Sepia | Warm paper surfaces and amber accents |
| `midnight` | Medianoche | Deep navy with an electric blue accent |
| `ocean` | Océano | Dark teal with a fresh aqua accent |
| `nord` | Nord | Arctic slate with a frost-blue accent |
| `rose` | Rosé | Soft blush surfaces with a vivid rose accent |
| `cinnamoroll` | Cinnamoroll | Dreamy pastel blue, cloud whites and a sky-blue accent |
| `contrast` | Alto contraste | Pure black, white text and high-visibility yellow |

Themes can be switched from the top bar or from **Settings → Apariencia**, where each
option includes a live color preview. The selection is persisted automatically.

Every dictionary defines the same 55 semantic keys, grouped into:

- **Surfaces** — cards, inputs, hover states and borders
- **Text** — primary, secondary, muted and on-dark
- **Accents** — primary, accent and danger pairs
- **Calendar** — panel, selected, today and timeline colors
- **Task cards** — priority-specific background and foreground pairs

Adding a new theme means creating one dictionary with the same keys and registering its
`ThemeInfo` in the `ThemeService` catalog — no view changes required.

---

## Roadmap

- [x] Nine selectable themes with persistence and live previews
- [x] Real calendar template and date-driven dashboard
- [x] Toast notifications and section transitions
- [x] Demo data and reproducible screenshot flags
- [x] Encrypted key vault with optional master password
- [x] Code notes with syntax highlighting (AvalonEdit)
- [x] Encrypted vault export/import
- [x] Encrypted vault attachments and AWS credentials import
- [x] Local profiles with optional password and per-profile databases
- [x] Multi-size app icon and window/taskbar integration
- [ ] Drag-and-drop task scheduling on the timeline
- [ ] Recurring tasks and reminders
- [ ] Command palette (`Ctrl+K`) for navigation and quick capture
- [x] Import `.env` files into the encrypted vault
- [x] Encrypted vault backups to a synchronized folder (5-version retention)
- [x] Encrypted vault backup to Google Drive over OAuth (app-private folder, 5-version retention)
- [ ] CSV / Markdown export of tasks and code notes
- [ ] Optional cloud sync backend
- [x] Build CI workflow
- [x] Automated test suite (xUnit) with CI test runs
- [x] Tagged GitHub releases with a packaged Windows build

---

## License

Released under the [MIT License](LICENSE).
