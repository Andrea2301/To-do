using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DoItNow.Localization;
using DoItNow.Models;
using DoItNow.Services;
using DoItNow.Services.Backup;
using DoItNow.Services.Drive;
using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DoItNow.ViewModels
{
    /// <summary>
    /// Ventana de respaldos del vault. Dos destinos con el mismo cifrado y la misma
    /// retención: una carpeta local sincronizada (OneDrive, Dropbox, Drive de escritorio)
    /// o Google Drive con OAuth.
    /// </summary>
    public partial class BackupViewModel : ObservableObject
    {
        public const string KeyFolderPath = "Backup_FolderPath";
        public const string KeyDestination = "Backup_Destination"; // "Folder" | "Drive"

        private readonly VaultService _vault;
        private readonly SettingsService _settings;
        private readonly DriveBackupCoordinator _drive;

        public ObservableCollection<VaultBackupFile> Backups { get; } = new();

        /// <summary>Se dispara cuando una restauración modificó la bóveda abierta.</summary>
        public event Action? VaultRestored;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsFolderMode), nameof(IsDriveMode), nameof(HasDestination))]
        [NotifyPropertyChangedFor(nameof(CanInteract), nameof(ShowCredentials), nameof(BackupsHeader))]
        [NotifyPropertyChangedFor(nameof(DestinationHint))]
        private bool _useDrive;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowCredentials))]
        private bool _hasCredentials;

        [ObservableProperty]
        private bool _isEditingCredentials;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ConnectionLabel), nameof(CanInteract), nameof(HasDestination))]
        private bool _isConnected;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanInteract), nameof(IsNotBusy))]
        private bool _isBusy;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasBackups))]
        private int _backupCount;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasFolder), nameof(CanInteract), nameof(HasDestination))]
        [NotifyPropertyChangedFor(nameof(FolderLabel), nameof(DestinationHint))]
        private string _folderPath = string.Empty;

        [ObservableProperty]
        private string _clientId = string.Empty;

        [ObservableProperty]
        private string _clientSecret = string.Empty;

        [ObservableProperty]
        private string _statusMessage = string.Empty;

        public bool IsFolderMode => !UseDrive;

        public bool IsDriveMode => UseDrive;

        public bool HasFolder => !string.IsNullOrWhiteSpace(FolderPath);

        public bool HasBackups => BackupCount > 0;

        public bool IsNotBusy => !IsBusy;

        public bool HasDestination => UseDrive ? IsConnected : HasFolder;

        /// <summary>Habilita las acciones que necesitan un destino listo y no están en curso.</summary>
        public bool CanInteract => HasDestination && !IsBusy;

        public bool ShowCredentials => UseDrive && (!HasCredentials || IsEditingCredentials);

        public string ConnectionLabel => IsConnected
            ? Loc.T("Conectado a Google Drive")
            : Loc.T("Sin conectar");

        public string FolderLabel => HasFolder
            ? FolderPath
            : Loc.T("Sin carpeta configurada");

        public string BackupsHeader => UseDrive
            ? Loc.T("RESPALDOS EN DRIVE")
            : Loc.T("RESPALDOS EN LA CARPETA");

        public string DestinationHint => UseDrive
            ? Loc.T("Solo se accede a la carpeta oculta appDataFolder de DoItNow.")
            : Loc.T("Elige una carpeta de OneDrive, Dropbox o Drive de escritorio para que se sincronice sola.");

        public BackupViewModel(VaultService vault, SettingsService? settings = null)
        {
            _vault = vault ?? throw new ArgumentNullException(nameof(vault));
            _settings = settings ?? new SettingsService();
            _drive = new DriveBackupCoordinator(_settings);
        }

        public async Task InitializeAsync()
        {
            FolderPath = await _settings.GetSettingAsync(KeyFolderPath);
            if (string.IsNullOrWhiteSpace(FolderPath))
            {
                FolderPath = SuggestFolder();
                await _settings.SetSettingAsync(KeyFolderPath, FolderPath);
            }

            var destination = await _settings.GetSettingAsync(KeyDestination, "Folder");
            UseDrive = string.Equals(destination, "Drive", StringComparison.OrdinalIgnoreCase);

            HasCredentials = await _drive.HasCredentialsAsync();
            IsConnected = await _drive.IsConnectedAsync();
            IsEditingCredentials = !HasCredentials;

            if (HasCredentials)
            {
                var (clientId, _) = await _drive.GetCredentialsAsync();
                ClientId = clientId;
            }

            await RefreshListAsync();
        }

        // --- Destino ---

        [RelayCommand]
        private async Task ShowFolderAsync()
        {
            if (!UseDrive) return;

            UseDrive = false;
            await _settings.SetSettingAsync(KeyDestination, "Folder");
            await RefreshListAsync();
        }

        [RelayCommand]
        private async Task ShowDriveAsync()
        {
            if (UseDrive) return;

            UseDrive = true;
            await _settings.SetSettingAsync(KeyDestination, "Drive");
            await RefreshListAsync();
        }

        [RelayCommand]
        private async Task ChooseFolderAsync()
        {
            var dialog = new OpenFolderDialog
            {
                Title = Loc.T("Elegir carpeta de respaldo"),
                InitialDirectory = Directory.Exists(FolderPath) ? FolderPath : string.Empty
            };

            if (dialog.ShowDialog() != true) return;

            FolderPath = dialog.FolderName;
            await _settings.SetSettingAsync(KeyFolderPath, FolderPath);
            await RefreshListAsync();
        }

        [RelayCommand]
        private void OpenFolder()
        {
            try
            {
                if (!Directory.Exists(FolderPath))
                {
                    StatusMessage = Loc.T("La carpeta todavía no existe.");
                    return;
                }

                Process.Start(new ProcessStartInfo(FolderPath) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                StatusMessage = Loc.F("No se pudo abrir la carpeta: {0}", ex.Message);
            }
        }

        // --- Lista y respaldos ---

        [RelayCommand]
        private async Task RefreshAsync()
        {
            if (IsBusy) return;
            await RefreshListAsync();
        }

        private async Task RefreshListAsync()
        {
            var service = await ResolveServiceAsync();
            if (service == null)
            {
                Backups.Clear();
                BackupCount = 0;
                return;
            }

            try
            {
                IsBusy = true;
                var files = await service.ListAsync();

                Backups.Clear();
                foreach (var file in files.OrderByDescending(f => f.ModifiedAt))
                    Backups.Add(file);

                BackupCount = Backups.Count;
                StatusMessage = BackupCount == 0
                    ? (UseDrive
                        ? Loc.T("Conecta la cuenta y pulsa «Respaldar ahora» para crear el primero.")
                        : Loc.T("Pulsa «Respaldar ahora» para crear el primer respaldo."))
                    : Loc.F("{0} respaldo(s) disponibles.", BackupCount);
            }
            catch (Exception ex)
            {
                if (UseDrive)
                    IsConnected = await _drive.IsConnectedAsync();

                StatusMessage = ex.Message;
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task BackupNowAsync()
        {
            if (IsBusy) return;

            if (!_vault.IsUnlocked)
            {
                StatusMessage = Loc.T("Desbloquea la bóveda antes de respaldarla.");
                return;
            }

            var service = await ResolveServiceAsync();
            if (service == null) return;

            var password = DialogService.AskPassword(
                Loc.T("Contraseña del respaldo"),
                Loc.T("El respaldo se cifra con esta contraseña antes de guardarlo. La necesitarás para restaurarlo."),
                confirm: true,
                requireMinLength: true);
            if (password == null) return;

            try
            {
                IsBusy = true;
                StatusMessage = Loc.T("Cifrando y guardando el respaldo…");

                var uploaded = await service.BackupAsync(password, DateTime.Now);

                StatusMessage = Loc.F("Respaldo creado: {0} ({1}).", uploaded.Name, uploaded.DisplaySize);
                ToastService.Success(Loc.T("Respaldo cifrado creado"), Loc.T("Respaldos"));

                await RefreshListAsync();
            }
            catch (Exception ex)
            {
                StatusMessage = Loc.F("No se pudo crear el respaldo: {0}", ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task RestoreAsync(VaultBackupFile? file)
        {
            if (file == null || IsBusy) return;

            if (!_vault.IsUnlocked)
            {
                StatusMessage = Loc.T("Desbloquea la bóveda antes de restaurar.");
                return;
            }

            var service = await ResolveServiceAsync();
            if (service == null) return;

            var confirmed = DialogService.Confirm(
                Loc.T("Restaurar respaldo"),
                Loc.F(
                    "Se importarán las entradas de «{0}» en la bóveda actual.\n\nLas entradas con el mismo nombre se actualizan; el resto se conserva.",
                    file.Name));
            if (!confirmed) return;

            var password = DialogService.AskPassword(
                Loc.T("Contraseña del respaldo"),
                Loc.T("Introduce la contraseña con la que se cifró este respaldo."));
            if (password == null) return;

            try
            {
                IsBusy = true;
                StatusMessage = Loc.T("Descargando y descifrando el respaldo…");

                var imported = await service.RestoreAsync(file.Id, password);

                VaultRestored?.Invoke();

                StatusMessage = Loc.F("{0} entrada(s) restauradas desde {1}.", imported, file.Name);
                ToastService.Success(
                    Loc.F("{0} entradas restauradas", imported),
                    Loc.T("Respaldos"));
            }
            catch (Exception ex)
            {
                StatusMessage = Loc.F("No se pudo restaurar: {0}", ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task DeleteAsync(VaultBackupFile? file)
        {
            if (file == null || IsBusy) return;

            var service = await ResolveServiceAsync();
            if (service == null) return;

            var confirmed = DialogService.Confirm(
                Loc.T("Eliminar respaldo"),
                Loc.F("¿Eliminar «{0}»? Esta acción no se puede deshacer.", file.Name));
            if (!confirmed) return;

            try
            {
                IsBusy = true;
                await service.DeleteAsync(file.Id);
                Backups.Remove(file);
                BackupCount = Backups.Count;
                StatusMessage = Loc.T("Respaldo eliminado.");
            }
            catch (Exception ex)
            {
                StatusMessage = Loc.F("No se pudo eliminar: {0}", ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }

        // --- Google Drive ---

        [RelayCommand]
        public async Task SaveCredentialsAsync()
        {
            if (IsBusy) return;

            if (string.IsNullOrWhiteSpace(ClientId) || string.IsNullOrWhiteSpace(ClientSecret))
            {
                StatusMessage = Loc.T("Completa el Client ID y el Client Secret.");
                return;
            }

            try
            {
                IsBusy = true;
                await _drive.SaveCredentialsAsync(ClientId, ClientSecret);

                HasCredentials = true;
                IsConnected = await _drive.IsConnectedAsync();
                IsEditingCredentials = false;
                ClientSecret = string.Empty;
                StatusMessage = Loc.T("Credenciales guardadas. Ahora conecta tu cuenta.");
                ToastService.Success(Loc.T("Credenciales de Google guardadas"), Loc.T("Google Drive"));
            }
            catch (Exception ex)
            {
                StatusMessage = Loc.F("No se pudieron guardar las credenciales: {0}", ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task ConnectAsync()
        {
            if (IsBusy) return;

            if (!HasCredentials)
            {
                IsEditingCredentials = true;
                StatusMessage = Loc.T("Guarda primero las credenciales de Google.");
                return;
            }

            try
            {
                IsBusy = true;
                StatusMessage = Loc.T("Esperando la autorización en el navegador…");

                await _drive.ConnectAsync(url =>
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }));

                IsConnected = true;
                StatusMessage = Loc.T("Cuenta conectada. Ya puedes crear respaldos.");
                ToastService.Success(Loc.T("Cuenta de Google conectada"), Loc.T("Google Drive"));

                await RefreshListAsync();
            }
            catch (Exception ex)
            {
                IsConnected = await _drive.IsConnectedAsync();
                StatusMessage = ex.Message;
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task DisconnectAsync()
        {
            if (IsBusy) return;

            try
            {
                IsBusy = true;
                await _drive.DisconnectAsync();
                IsConnected = false;
                Backups.Clear();
                BackupCount = 0;
                StatusMessage = Loc.T("Cuenta desconectada. Los respaldos siguen en tu Drive.");
            }
            catch (Exception ex)
            {
                StatusMessage = Loc.F("No se pudo desconectar: {0}", ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private void EditCredentials()
        {
            IsEditingCredentials = true;
            StatusMessage = Loc.T("Cambiar el Client ID desconecta la cuenta actual.");
        }

        [RelayCommand]
        private void OpenConsole()
        {
            try
            {
                Process.Start(new ProcessStartInfo(
                    "https://console.cloud.google.com/apis/credentials") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                StatusMessage = Loc.F("No se pudo abrir el navegador: {0}", ex.Message);
            }
        }

        // --- Utilidades ---

        private async Task<BackupService?> ResolveServiceAsync()
        {
            if (UseDrive)
            {
                if (!IsConnected)
                {
                    StatusMessage = Loc.T("Conecta tu cuenta de Google primero.");
                    return null;
                }

                return new BackupService(await _drive.CreateStoreAsync(), _vault);
            }

            if (!HasFolder)
            {
                StatusMessage = Loc.T("Elige una carpeta de respaldo.");
                return null;
            }

            return new BackupService(new FolderBackupStore(FolderPath), _vault);
        }

        private static string SuggestFolder()
        {
            var oneDrive = Environment.GetEnvironmentVariable("OneDrive")
                ?? Environment.GetEnvironmentVariable("OneDriveConsumer");

            var root = !string.IsNullOrWhiteSpace(oneDrive) && Directory.Exists(oneDrive)
                ? oneDrive
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

            return Path.Combine(root, "DoItNow", "Backups");
        }
    }
}
