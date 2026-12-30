using System;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.IO;
using System.Text.RegularExpressions;
using System.IO.Compression;
using System.Threading.Tasks;
using System.Net;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Collections.Generic; // Added for HashSet

using CrusaderWars.unit_mapper;
namespace CWUpdater
{
    public partial class AutoUpdater : Form
    {
        private static readonly HttpClient httpClient = new HttpClient(); // Added this line

        private string? DownloadUrl { get; set; } // Made nullable
        private string? UpdateVersion { get; set; } // Made nullable
        private string? CurrentVersion { get; set; } // Made nullable
        private bool IsUnitMappers { get; set; }

        public AutoUpdater()
        {
            Logger.Log("Initializing AutoUpdater form.");
            if (GetArguments())
            {
                // If CurrentVersion was not provided as an argument, try to read it from a local file
                if (string.IsNullOrEmpty(CurrentVersion))
                {
                    string currentDir = AppDomain.CurrentDomain.BaseDirectory.Replace(@"\data\updater", "");
                    string versionFileName = IsUnitMappers ? "um_version.txt" : "app_version.txt";
                    string versionFilePath = Path.Combine(currentDir, versionFileName);
                    CurrentVersion = ReadVersionFromFile(versionFilePath);
                    if (!string.IsNullOrEmpty(CurrentVersion))
                    {
                        Logger.Log($"Current version read from file: {CurrentVersion}");
                    }
                    else
                    {
                        Logger.Log($"Could not read current version from {versionFilePath}.");
                    }
                }

                InitializeComponent();
                this.TopMost = true;

                if (!string.IsNullOrEmpty(UpdateVersion))
                {
                    var displayUpdateVersion = UpdateVersion.Trim();
                    if (!displayUpdateVersion.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                    {
                        displayUpdateVersion = "v" + displayUpdateVersion;
                    }

                    if (!string.IsNullOrEmpty(CurrentVersion))
                    {
                        var displayCurrentVersion = CurrentVersion.Trim();
                        if (!displayCurrentVersion.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                        {
                            displayCurrentVersion = "v" + displayCurrentVersion;
                        }
                        VersionLabel.Text = $"{displayCurrentVersion} -> {displayUpdateVersion}";
                    }
                    else
                    {
                        VersionLabel.Text = $"Updating to {displayUpdateVersion}";
                    }
                }
                else
                {
                    VersionLabel.Visible = false;
                }

                if (IsUnitMappers)
                {
                    TitleLabel.Text = "New Unit Mappers Update Available!";
                    WarningLabel.Hide();
                }
                this.TopMost = false;
            }
            else
            {
                Logger.Log("Failed to get required arguments. Exiting.");
                Environment.Exit(1);
            }
        }

        bool GetArguments()
        {
            string[] args = Environment.GetCommandLineArgs();
            Logger.Log($"Arguments received: {string.Join(" ", args)}");

            // CWUpdater.exe <DownloadUrl> <NewVersion> <CurrentVersion> <isUnitMappers>
            // args[0] is the executable/DLL path, so the 4 real arguments occupy args[1..4].
            // All arguments are now required for clarity.
            if (args.Length == 5)
            {
                DownloadUrl = args[1];
                CurrentVersion = args[2];
                UpdateVersion = args[3];
                IsUnitMappers = bool.TryParse(args[4], out bool parsedIsUnitMappers) && parsedIsUnitMappers;
                Logger.Log($"Update detected. URL: {DownloadUrl}, Current Version: {CurrentVersion}, New Version: {UpdateVersion},  Is Unit Mappers: {IsUnitMappers}");
                return true;
            }

            Logger.Log("Invalid number of arguments. Expected: <DownloadUrl> <NewVersion> <CurrentVersion> <isUnitMappers>");
            return false;
        }

        private string? ReadVersionFromFile(string filePath)
        {
            Logger.Log($"Attempting to read version from file: {filePath}");
            try
            {
                if (File.Exists(filePath))
                {
                    string content = File.ReadAllText(filePath);
                    Match match = Regex.Match(content, @"version\s*=\s*""([^""]*)""");
                    if (match.Success)
                    {
                        Logger.Log($"Version '{match.Groups[1].Value}' found in file.");
                        return match.Groups[1].Value;
                    }
                    else
                    {
                        Logger.Log($"Version pattern not found in file: {filePath}");
                        return null;
                    }
                }
                else
                {
                    Logger.Log($"Version file not found: {filePath}");
                    return null;
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"Error reading version from file '{filePath}': {ex.Message}");
                return null;
            }
        }

        private string? GetCrusaderWarsExecutable() // Changed return type to nullable
        {
            // Use the same robust pathing logic as the ApplyUpdate method
            string? currentDir = AppDomain.CurrentDomain.BaseDirectory.Replace(@"\data\updater", "");
            if (string.IsNullOrEmpty(currentDir))
            {
                Logger.Log("Could not determine the application's root directory.");
                return null;
            }

            string exe1 = Path.Combine(currentDir, "CrusaderWars.exe");
            string exe2 = Path.Combine(currentDir, "Crusader Wars.exe");
            string exe3 = Path.Combine(currentDir, "CrusaderConflicts.exe"); // New executable name

            if (File.Exists(exe1)) return exe1;
            if (File.Exists(exe2)) return exe2;
            if (File.Exists(exe3)) return exe3; // Check for the new executable name

            Logger.Log("Neither CrusaderWars.exe, Crusader Wars.exe, nor CrusaderConflicts.exe was found.");
            return null;
        }

        private async void btnUpdate_Click(object sender, EventArgs e)
        {
            try
            {
                Logger.Log("Update button clicked.");

                // Delete the skipped version file if it exists
                string currentDir = AppDomain.CurrentDomain.BaseDirectory.Replace(@"\data\updater", "");
                string skipFileName = IsUnitMappers ? "um_skipped_version.txt" : "app_skipped_version.txt";
                string skipFilePath = Path.Combine(currentDir, skipFileName);
                if (File.Exists(skipFilePath))
                {
                    try
                    {
                        File.Delete(skipFilePath);
                        Logger.Log($"Deleted skipped version file: {skipFilePath}");
                    }
                    catch (Exception ex)
                    {
                        Logger.Log($"Could not delete skipped version file: {ex.Message}");
                    }
                }

                btnUpdate.Enabled = false;
                btnUpdate.Text = "Updating..";
                if (DownloadUrl != null) // Added null check for DownloadUrl
                {
                    await DownloadUpdateAsync(DownloadUrl);
                }
                else
                {
                    Logger.Log("Download URL is null. Cannot proceed with update.");
                    MessageBox.Show("Error: Download URL is missing.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Environment.Exit(1);
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"An error occurred in btnUpdate_Click: {ex.ToString()}");
                string? executable = GetCrusaderWarsExecutable(); // Changed to nullable
                if (executable != null)
                {
                    Process.Start(new ProcessStartInfo(executable) { UseShellExecute = true });
                }
                Environment.Exit(1);
            }

        }

        public async Task DownloadUpdateAsync(string downloadUrl)
        {
            Logger.Log($"Starting download from: {downloadUrl}");

            try
            {
                string downloadPath = Path.Combine(Path.GetTempPath(), "update.zip");

                // Replaced WebClient with HttpClient
                using (HttpResponseMessage response = await httpClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead))
                {
                    response.EnsureSuccessStatusCode();

                    long? totalBytes = response.Content.Headers.ContentLength;
                    using (Stream contentStream = await response.Content.ReadAsStreamAsync())
                    using (FileStream fileStream = new FileStream(downloadPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
                    {
                        var buffer = new byte[8192];
                        long totalBytesRead = 0;
                        int bytesRead;

                        while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
                        {
                            await fileStream.WriteAsync(buffer, 0, bytesRead);
                            totalBytesRead += bytesRead;

                            if (totalBytes.HasValue)
                            {
                                int progressPercentage = (int)((double)totalBytesRead / totalBytes.Value * 100);
                                this.Invoke((MethodInvoker)delegate
                                {
                                    label1.Text = progressPercentage.ToString() + "%";
                                });
                            }
                        }
                    }
                }

                // Verify the downloaded file hash
                if (!await VerifyUpdatePackage(downloadPath, downloadUrl))
                {
                    Logger.Log("Update verification failed. The downloaded file may be corrupt. Aborting update.");
                    MessageBox.Show($"Update verification failed. The downloaded file may be corrupt or tampered with. Please try again.\n\nDownload URL: {downloadUrl}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    this.Close();
                    return;
                }
                Logger.Log("Update package verified successfully.");


                Console.WriteLine("Update downloaded successfully.");

                Logger.Log("Update downloaded successfully.");

                if (!IsUnitMappers)
                {
                    Logger.Log("Applying application update.");
                    await ApplyUpdate(downloadPath, AppDomain.CurrentDomain.BaseDirectory.Replace(@"\data\updater", ""));
                }
                else
                {
                    Logger.Log("Applying Unit Mappers update.");
                    // Mappers live under unit_mappers\attila; schemas stay under unit_mappers\schemas.
                    string unitMappersRoot = AppDomain.CurrentDomain.BaseDirectory.Replace(@"\data\updater", @"\unit_mappers");
                    await ApplyUnitMappersUpdate(downloadPath, unitMappersRoot);
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"Error downloading update: {ex.ToString()}");
                MessageBox.Show($"Error downloading update: {ex.Message}", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                this.Close();
            }

        }

        private async Task RetryActionAsync(Action action, string actionName)
        {
            int maxRetries = 10;
            int delayMilliseconds = 1500;
            for (int i = 0; i < maxRetries; i++)
            {
                try
                {
                    action();
                    Logger.Log($"Action '{actionName}' successful.");
                    return; // Success
                }
                catch (IOException ex) when (i < maxRetries - 1)
                {
                    Logger.Log($"Action '{actionName}' failed on attempt {i + 1} with error: {ex.Message}. Retrying in {delayMilliseconds}ms...");
                    await Task.Delay(delayMilliseconds);
                }
                // On the last attempt, the exception will be re-thrown and caught by the calling method.
            }
        }

        public async Task ApplyUpdate(string updateFilePath, string applicationPath)
        {
            Logger.Log($"Applying update from '{updateFilePath}' to '{applicationPath}'.");
            label1.Text = "Applying update...";
            string backupPath = Path.Combine(Path.GetTempPath(), "app_backup");
            string tempDirectory = Path.Combine(Path.GetTempPath(), "update");
            string mainAppRoot = AppDomain.CurrentDomain.BaseDirectory.Replace(@"\data\updater", "");
            string updaterDirInMainApp = Path.Combine(mainAppRoot, "data", "updater"); // This is the directory of the running updater

            try
            {
                // Step 1: Backup existing files
                Logger.Log("Backing up application files.");
                BackupApplicationFiles(applicationPath, backupPath);

                if (Directory.Exists(tempDirectory))
                {
                    Directory.Delete(tempDirectory, true);
                }

                try // NEW: Specific try block for ZipException
                {
                    Logger.Log("Extracting update file.");
                    // Secure extraction to prevent path traversal (Zip Slip)
                    using (ZipArchive archive = ZipFile.OpenRead(updateFilePath))
                    {
                        foreach (ZipArchiveEntry entry in archive.Entries)
                        {
                            string fullPath = Path.GetFullPath(Path.Combine(tempDirectory, entry.FullName));

                            if (!fullPath.StartsWith(tempDirectory, StringComparison.OrdinalIgnoreCase))
                            {
                                throw new IOException("Detected attempt to extract file outside of the destination directory.");
                            }

                            if (Path.GetFileName(fullPath).Length == 0)
                            {
                                // It's a directory, create it
                                Directory.CreateDirectory(fullPath);
                            }
                            else
                            {
                                string? parentDir = Path.GetDirectoryName(fullPath);
                                if (parentDir != null) Directory.CreateDirectory(parentDir);
                                entry.ExtractToFile(fullPath, true);
                            }
                        }
                    }

                    // Safeguard: Check if the extracted directory is empty
                    if (!Directory.EnumerateFileSystemEntries(tempDirectory).Any())
                    {
                        throw new System.IO.InvalidDataException("The update archive is empty and cannot be applied.");
                    }

                    // --- START SELF-UPDATE LOGIC ---
                    // Only perform self-update check for the main application, not unit mappers
                    if (!IsUnitMappers)
                    {
                        string[] newUpdaters = Directory.GetFiles(tempDirectory, "CWUpdater.exe", SearchOption.AllDirectories);
                        if (newUpdaters.Length > 0)
                        {
                            string newUpdaterPath = newUpdaters[0];
                            string currentUpdaterPath = System.Reflection.Assembly.GetExecutingAssembly().Location;

                            if (File.Exists(newUpdaterPath) && IsNewerUpdater(newUpdaterPath, currentUpdaterPath))
                            {
                                Logger.Log("Newer updater found. Staging self-update.");
                                string tempUpdater = Path.Combine(Path.GetTempPath(), "CWUpdater_new.exe");
                                File.Copy(newUpdaterPath, tempUpdater, true);

                                // Reconstruct arguments, ensuring they are quoted
                                string originalArgs = string.Join(" ", Environment.GetCommandLineArgs().Skip(1).Select(a => $"\"{a}\""));

                                string batchScript = $@"
@echo off
echo Waiting for original updater to close...
timeout /t 2 /nobreak > NUL
echo Replacing updater...
move /Y ""{tempUpdater}"" ""{currentUpdaterPath}""
echo Relaunching updater to continue the update...
start """" ""{currentUpdaterPath}"" {originalArgs}
del ""%~f0""
";
                                string batchPath = Path.Combine(Path.GetTempPath(), "update_updater.bat");
                                File.WriteAllText(batchPath, batchScript);

                                Process.Start(new ProcessStartInfo(batchPath) { CreateNoWindow = true, UseShellExecute = false });
                                Logger.Log("Launched self-update script. Exiting current instance.");
                                Environment.Exit(0); // Exit to allow the batch file to replace this exe
                            }
                            else
                            {
                                Logger.Log("No new updater found or it's not newer. Proceeding with normal application update.");
                            }
                        }
                    }
                    // --- END SELF-UPDATE LOGIC ---


                    if (IsUnitMappers)
                    {
                        // For Unit Mappers, use a more robust rename-and-replace strategy with retries
                        // Determine the game type from a 'game.txt' file in the extracted update
                        string gameType = "attila"; // Default to attila
                        string sourceRootForGameFile = tempDirectory;
                        var subdirsForGameFile = Directory.GetDirectories(tempDirectory);
                        if (subdirsForGameFile.Length == 1 && !Directory.GetFiles(tempDirectory).Any())
                        {
                            sourceRootForGameFile = subdirsForGameFile[0];
                        }
                        string gameFilePath = Path.Combine(sourceRootForGameFile, "game.txt");
                        if (File.Exists(gameFilePath))
                        {
                            string content = File.ReadAllText(gameFilePath).Trim();
                            if (content.Equals("rome_2", StringComparison.OrdinalIgnoreCase))
                            {
                                gameType = "rome_2";
                            }
                        }
                        Logger.Log($"Determined game type for unit mapper update: {gameType}");

                        // Validate game.txt content
                        if (gameType != "attila" && gameType != "rome_2")
                        {
                            throw new System.IO.InvalidDataException($"Invalid game type '{gameType}' specified in game.txt. Only 'attila' or 'rome_2' are supported.");
                        }

                        // Validate game.txt content
                        if (gameType != "attila" && gameType != "rome_2")
                        {
                            throw new System.IO.InvalidDataException($"Invalid game type '{gameType}' specified in game.txt. Only 'attila' or 'rome_2' are supported.");
                        }

                        // Construct the final application path based on the game type
                        string finalApplicationPath = Path.Combine(applicationPath, gameType);
                        string cleanApplicationPath = finalApplicationPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                        Logger.Log("Starting unit mapper update using rename-and-replace strategy.");

                        // Preserve Custom folders by moving them to a temporary location
                        string customMappersBackupPath = Path.Combine(Path.GetTempPath(), "cw_custom_mappers_backup");
                        if (Directory.Exists(customMappersBackupPath))
                        {
                            Directory.Delete(customMappersBackupPath, true);
                        }
                        Directory.CreateDirectory(customMappersBackupPath);

                        if (Directory.Exists(applicationPath))
                        {
                            var customDirs = Directory.GetDirectories(applicationPath)
                                .Where(d =>
                                {
                                    string tagFile = Path.Combine(d, "tag.txt");
                                    if (File.Exists(tagFile))
                                    {
                                        try
                                        {
                                            string tag = File.ReadAllText(tagFile).Trim();
                                            bool isCustom = tag.StartsWith("Custom", StringComparison.OrdinalIgnoreCase);
                                            if (isCustom)
                                            {
                                                Logger.Log($"Found custom mapper to preserve: {Path.GetFileName(d)} with tag '{tag}'");
                                            }
                                            return isCustom;
                                        }
                                        catch (Exception ex)
                                        {
                                            Logger.Log($"Error reading tag file {tagFile}: {ex.Message}");
                                            return false;
                                        }
                                    }
                                    return false;
                                });

                            foreach (var dir in customDirs)
                            {
                                string dirName = Path.GetFileName(dir);
                                string destination = Path.Combine(customMappersBackupPath, dirName);
                                Logger.Log($"Backing up custom mapper: {dir} to {destination}");
                                await RetryActionAsync(() => MoveDirectoryCrossVolume(dir, destination), $"Backup custom mapper {dirName}");
                            }
                        }

                        string oldDirectory = cleanApplicationPath + "_old";
                        // 1. Clean up any leftover old directory from a previous failed update
                        if (Directory.Exists(oldDirectory))
                        {
                            Logger.Log($"Deleting leftover old directory: {oldDirectory}");
                            await RetryActionAsync(() => Directory.Delete(oldDirectory, true), "Delete leftover _old directory");
                        }

                        // 2. Rename current directory to _old
                        if (Directory.Exists(applicationPath))
                        {
                            Logger.Log($"Renaming '{applicationPath}' to '{oldDirectory}'.");
                            await RetryActionAsync(() => MoveDirectoryCrossVolume(applicationPath, oldDirectory), "Rename current to _old");
                        }

                        // 3. Move the new directory into place
                        // Handle GitHub's container folder in zips
                        string sourceRoot = tempDirectory;
                        var subdirectories = Directory.GetDirectories(tempDirectory);
                        if (subdirectories.Length == 1 && !Directory.GetFiles(tempDirectory).Any())
                        {
                            sourceRoot = subdirectories[0];
                            Logger.Log($"Update content found in sub-directory: {sourceRoot}");
                        }
                        Logger.Log($"Moving content from '{sourceRoot}' to '{applicationPath}'.");
                        await RetryActionAsync(() => MoveDirectoryCrossVolume(sourceRoot, applicationPath), "Move new to current");

                        // Restore Custom_ folders
                        if (Directory.Exists(customMappersBackupPath))
                        {
                            foreach (var dir in Directory.GetDirectories(customMappersBackupPath))
                            {
                                string dirName = Path.GetFileName(dir);
                                string destination = Path.Combine(cleanApplicationPath, dirName);

                                // NEW: Check if a directory with the same name exists in the destination (from the update package)
                                if (Directory.Exists(destination))
                                {
                                    Logger.Log($"Conflicting directory '{destination}' found from update package. Deleting to prioritize user's custom mapper.");
                                    await RetryActionAsync(() => Directory.Delete(destination, true), $"Delete conflicting custom mapper {dirName}");
                                }

                                Logger.Log($"Restoring custom mapper: {dir} to {destination}");
                                await RetryActionAsync(() => MoveDirectoryCrossVolume(dir, destination), $"Restore custom mapper {dirName}");
                            }
                            Directory.Delete(customMappersBackupPath, true);
                        }

                        // 4. Delete the old directory
                        if (Directory.Exists(oldDirectory))
                        {
                            try
                            {
                                Logger.Log($"Update successful, deleting old directory: {oldDirectory}");
                                await RetryActionAsync(() => Directory.Delete(oldDirectory, true), "Delete _old directory");
                            }
                            catch (Exception ex)
                            {
                                // If cleanup fails, log it as a warning but don't fail the whole update.
                                Logger.Log($"[WARNING] Could not delete old directory '{oldDirectory}' after update. It can be manually removed. Error: {ex.Message}");
                            }
                        }
                    }
                    else // Existing logic for App Updater
                    {
                        // Delete obsolete files and directories
                        Logger.Log("Deleting obsolete files and directories.");
                        DeleteObsoleteFilesAndDirectories(applicationPath, tempDirectory);

                        // Clean up the legacy CW.lnk shortcut (renamed to CC.lnk). Only CW.lnk is removed; CC.lnk is never touched.
                        string legacyShortcutPath = Path.Combine(applicationPath, "CW.lnk");
                        if (File.Exists(legacyShortcutPath))
                        {
                            try
                            {
                                await RetryActionAsync(() => File.Delete(legacyShortcutPath), "Delete legacy CW.lnk");
                                Logger.Log($"Deleted legacy shortcut: {legacyShortcutPath}");
                            }
                            catch (Exception ex)
                            {
                                // Cleanup failure must not fail the whole update.
                                Logger.Log($"[WARNING] Could not delete legacy CW.lnk '{legacyShortcutPath}': {ex.Message}");
                            }
                        }

                        // Copy new and updated files
                        Logger.Log("Copying new and updated files.");
                        foreach (var file in Directory.GetFiles(tempDirectory, "*", SearchOption.AllDirectories))
                        {
                            // This part remains unchanged for the app updater
                            string relativePath = file.Substring(tempDirectory.Length + 1);
                            string parentFolder = relativePath.Split(Path.DirectorySeparatorChar)[0];
                            string finalRelativePath = relativePath.Replace($"{parentFolder}{Path.DirectorySeparatorChar}", "");
                            string destinationPath = Path.Combine(applicationPath, finalRelativePath);

                            if (destinationPath.StartsWith(updaterDirInMainApp, StringComparison.OrdinalIgnoreCase))
                            {
                                Logger.Log($"Skipping copy of updater file: {file} to {destinationPath}");
                                continue;
                            }

                            string unitMappersDir = Path.Combine(applicationPath, "unit_mappers");
                            string settingsDir = Path.Combine(applicationPath, "settings");
                            string battleFilesDir = Path.Combine(applicationPath, "data", UnitMappers_BETA.BattleFilesDirName);
                            string rome2BattleFilesDir = Path.Combine(applicationPath, "data", "rome_2_battle_files");
                            string saveFileDataDir = Path.Combine(applicationPath, "data", "save_file_data");

                            if (destinationPath.StartsWith(unitMappersDir, StringComparison.OrdinalIgnoreCase) ||
                                destinationPath.StartsWith(settingsDir, StringComparison.OrdinalIgnoreCase) ||
                                destinationPath.StartsWith(battleFilesDir, StringComparison.OrdinalIgnoreCase) ||
                                destinationPath.StartsWith(rome2BattleFilesDir, StringComparison.OrdinalIgnoreCase) ||
                                destinationPath.StartsWith(saveFileDataDir, StringComparison.OrdinalIgnoreCase))
                            {
                                Logger.Log($"Skipping overwrite of file in protected directory: {finalRelativePath}");
                                continue;
                            }

                            string? destinationDir = Path.GetDirectoryName(destinationPath);
                            if (destinationDir != null && !Directory.Exists(destinationDir))
                            {
                                Directory.CreateDirectory(destinationDir);
                            }

                            File.Copy(file, destinationPath, true);
                        }
                    }


                    // Migrate legacy flat units_cards_names folders into attila\ after the
                    // copy loop, so package-shipped data\units_cards_names\{game}\... content
                    // lands first and the attila-exists guard prevents clobbering (C5).
                    await MigrateUnitsCardsNamesFolder(applicationPath);
                    // Step 5: Clean up backup if update was successful
                    Logger.Log("Update successful, deleting backup.");
                    Directory.Delete(backupPath, true);

                    // Add this confirmation message
                    MessageBox.Show("Update completed successfully! The application will now restart.",
                                    "Update Successful",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Information);

                    Console.WriteLine("Update applied successfully.");
                    Logger.Log("Update applied successfully.");
                    RestartApplication();
                }
                catch (System.IO.InvalidDataException ex) // Corrected exception type
                {
                    Logger.Log($"Error extracting update file (corrupt/incomplete ZIP or empty archive): {ex.ToString()}");
                    MessageBox.Show(
                        $"The downloaded update file is corrupt, incomplete, or empty. Please check your internet connection and try again.\n\nError: {ex.Message}",
                        "Crusader Conflicts: Update Failed",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error
                    );
                    if (File.Exists(updateFilePath))
                    {
                        try
                        {
                            File.Delete(updateFilePath);
                            Logger.Log($"Deleted corrupt update file: {updateFilePath}");
                        }
                        catch (Exception deleteEx)
                        {
                            Logger.Log($"Failed to delete corrupt update file '{updateFilePath}': {deleteEx.Message}");
                        }
                    }
                    RestartApplication(false); // Restart main app without updating version
                }
                catch (UnauthorizedAccessException uaEx)
                {
                    Logger.Log($"Access Denied Error during update: {uaEx.ToString()}");
                    MessageBox.Show(
                        "The updater was blocked from modifying a file or directory.\n\n" +
                        "This is often caused by Antivirus software or Windows' 'Controlled Folder Access' feature.\n\n" +
                        "Please try the following:\n" +
                        "1. Run the main application as an Administrator.\n" +
                        "2. Add an exception for 'CrusaderConflicts.exe' and 'CWUpdater.exe' in your antivirus software.\n" +
                        "3. Temporarily disable 'Controlled Folder Access' in Windows Security settings.\n\n" +
                        $"Technical Details: {uaEx.Message}",
                        "Crusader Conflicts: Update Failed (Access Denied)",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error
                    );
                    Logger.Log("Rolling back to backup due to UnauthorizedAccessException.");
                    RestoreBackup(backupPath, applicationPath);
                    this.Close();
                }
            }
            catch (IOException ioEx)
            {
                Logger.Log($"I/O Error during update after multiple retries: {ioEx.ToString()}");
                MessageBox.Show(
                    "The updater could not access a file or directory because it is locked by another process.\n\n" +
                    "This is often caused by Antivirus software or a cloud sync client (like Dropbox, OneDrive, or MEGA).\n\n" +
                    "Please try the following:\n" +
                    "1. Temporarily pause your cloud sync client.\n" +
                    "2. Add an exception for 'CrusaderConflicts.exe' and 'CWUpdater.exe' in your antivirus software.\n" +
                    "3. Close any other programs that might be accessing the application folder and try again.\n\n" +
                    $"Technical Details: {ioEx.Message}",
                    "Crusader Conflicts: Update Failed (File Locked)",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                Logger.Log("Rolling back to backup due to IOException.");
                RestoreBackup(backupPath, applicationPath);
                this.Close();
            }
            catch (Exception ex) // Existing general catch
            {
                Logger.Log($"Error applying update: {ex.ToString()}");
                MessageBox.Show($"Error applying update: {ex.Message}{ex.TargetSite}", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                // Step 6: Rollback to the backup if an error occurs
                Logger.Log("Rolling back to backup.");
                RestoreBackup(backupPath, applicationPath);
                this.Close();
            }
            finally
            {
                // Clean up the temp directory
                if (Directory.Exists(tempDirectory))
                {
                    Directory.Delete(tempDirectory, true);
                }
            }

        }
        /// <summary>
        /// Applies a unit mappers update. A package that ships an 'attila' folder at its root is merged
        /// into the unit_mappers root (so its 'attila' lands at unit_mappers\attila); legacy packages with
        /// mappers at the package root are merged into unit_mappers\attila. unit_mappers\schemas stays in
        /// place. Existing mapper folders at the old root location (pre-attila layout) are migrated into
        /// attila first, and merge semantics preserve custom mappers.
        /// </summary>
        public async Task ApplyUnitMappersUpdate(string updateFilePath, string unitMappersRoot)
        {
            Logger.Log($"Applying unit mappers update from '{updateFilePath}' to root '{unitMappersRoot}'.");
            label1.Text = "Applying update...";

            string attilaDir = Path.Combine(unitMappersRoot, "attila");
            string schemasDir = Path.Combine(unitMappersRoot, "schemas");
            string tempDirectory = Path.Combine(Path.GetTempPath(), "update");
            string backupPath = Path.Combine(Path.GetTempPath(), "app_backup");

            try
            {
                // Ensure the root exists (fresh installs may not have it yet).
                Directory.CreateDirectory(unitMappersRoot);

                // Step 1: Backup existing files (schemas + mappers)
                Logger.Log("Backing up unit mappers files.");
                BackupApplicationFiles(unitMappersRoot, backupPath);

                if (Directory.Exists(tempDirectory))
                {
                    Directory.Delete(tempDirectory, true);
                }
                try
                {
                    Logger.Log("Extracting update file.");
                    ZipFile.ExtractToDirectory(updateFilePath, tempDirectory);

                    if (!Directory.EnumerateFileSystemEntries(tempDirectory).Any())
                    {
                        throw new System.IO.InvalidDataException("The update archive is empty and cannot be applied.");
                    }

                    // Handle GitHub's container folder in zips
                    string sourceRoot = tempDirectory;
                    var subdirectories = Directory.GetDirectories(tempDirectory);
                    if (subdirectories.Length == 1 && !Directory.GetFiles(tempDirectory).Any())
                    {
                        sourceRoot = subdirectories[0];
                        Logger.Log($"Update content found in sub-directory: {sourceRoot}");
                    }

                    // Detect the package shape: new packages ship an 'attila' folder at their root
                    // (matching the cc-mappers repo layout), legacy packages keep mappers at the root.
                    bool packageShipsAttila = Directory.Exists(Path.Combine(sourceRoot, "attila"));
                    Logger.Log($"Package ships 'attila' folder: {packageShipsAttila}.");

                    // Step 2: One-time migration of the old structure.
                    // Old layout: mapper folders + schemas directly under unit_mappers.
                    // New layout: mapper folders under unit_mappers\attila, schemas stay at unit_mappers\schemas.
                    // Only DIRECTORIES are migrated; loose files at the root (e.g. README.md, LICENSE) stay in place.
                    var nonMigratedFolderNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "attila",   // already the new target location
                        "rome_2",   // reserved for the Rome 2 mapper set; never migrate into attila
                        "schemas"   // schemas stay at unit_mappers\schemas
                    };

                    var stragglers = Directory.GetDirectories(unitMappersRoot)
                        .Where(d => !nonMigratedFolderNames.Contains(Path.GetFileName(d)))
                        .ToList();

                    if (stragglers.Any())
                    {
                        Logger.Log("Old unit mappers structure detected. Migrating mapper folders into 'attila' subdirectory.");
                        Directory.CreateDirectory(attilaDir);

                        foreach (var entry in stragglers)
                        {
                            string entryName = Path.GetFileName(entry);
                            string migrationTarget = Path.Combine(attilaDir, entryName);

                            // If the new update package or an existing mapper already provides this folder,
                            // prefer the incoming content: delete the old copy so the update content wins.
                            if (Directory.Exists(migrationTarget))
                            {
                                Logger.Log($"'{entryName}' already exists in attila; old copy will be replaced by update content.");
                                await RetryActionAsync(() => Directory.Delete(entry, true), $"Delete old root entry {entryName}");
                            }
                            else
                            {
                                Logger.Log($"Migrating '{entryName}' into attila.");
                                await RetryActionAsync(() => MoveDirectoryCrossVolume(entry, migrationTarget), $"Migrate {entryName}");
                            }
                        }
                    }

                    // Step 3: Merge the new mapper content in place.
                    // New packages ship an 'attila' folder at their root, so they are merged into the
                    // unit_mappers root and land at unit_mappers\attila (no attila\attila nesting).
                    // Legacy packages keep mappers at the package root and are merged into unit_mappers\attila.
                    // Merging (rather than clearing) preserves custom mappers and avoids an empty-attila window.
                    // ponytail: merge never prunes, so mapper folders removed upstream linger; upgrade path is
                    // to diff against a package manifest and delete the leftovers.
                    if (packageShipsAttila)
                    {
                        Logger.Log($"Merging package content from '{sourceRoot}' into '{unitMappersRoot}'.");
                        CopyDirectoryContents(sourceRoot, unitMappersRoot);
                    }
                    else
                    {
                        Logger.Log($"Merging legacy package content from '{sourceRoot}' into '{attilaDir}'.");
                        Directory.CreateDirectory(attilaDir);
                        foreach (var file in Directory.GetFiles(sourceRoot, "*", SearchOption.AllDirectories))
                        {
                            string relativePath = file.Substring(sourceRoot.Length + 1);

                            // 'schemas' belongs at unit_mappers\schemas (handled in Step 5) and must not be nested into attila.
                            string topFolder = relativePath.Split(Path.DirectorySeparatorChar)[0];
                            if (topFolder.Equals("schemas", StringComparison.OrdinalIgnoreCase))
                            {
                                Logger.Log($"Skipping '{relativePath}' (schemas are copied to the root schemas directory).");
                                continue;
                            }

                            string destinationPath = Path.Combine(attilaDir, relativePath);
                            string? destinationDir = Path.GetDirectoryName(destinationPath);
                            if (!string.IsNullOrEmpty(destinationDir) && !Directory.Exists(destinationDir))
                            {
                                Directory.CreateDirectory(destinationDir);
                            }
                            File.Copy(file, destinationPath, true);
                        }
                    }
                    // Note: a package mapper that collides with a user's Custom_* mapper overwrites it (standard unzip-over semantics).

                    // Step 5: Ensure schemas directory exists at the root level (update may also ship schemas).
                    // Schemas from the update package are copied to unit_mappers\schemas (never into attila).
                    string sourceSchemasDir = Path.Combine(sourceRoot, "schemas");
                    if (Directory.Exists(sourceSchemasDir))
                    {
                        Logger.Log($"Copying schemas from update package to '{schemasDir}'.");
                        Directory.CreateDirectory(schemasDir);
                        foreach (var file in Directory.GetFiles(sourceSchemasDir, "*", SearchOption.AllDirectories))
                        {
                            string relativePath = file.Substring(sourceSchemasDir.Length + 1);
                            string destinationPath = Path.Combine(schemasDir, relativePath);
                            string? destinationDir = Path.GetDirectoryName(destinationPath);
                            if (!string.IsNullOrEmpty(destinationDir) && !Directory.Exists(destinationDir))
                            {
                                Directory.CreateDirectory(destinationDir);
                            }
                            File.Copy(file, destinationPath, true);
                        }
                    }
                    Directory.CreateDirectory(schemasDir); // Ensure it always exists even if the package has no schemas

                    // Step 5.5: Clean up residual old structure folders at unit_mappers root.
                    // These are mapper folders left over from failed/partial previous migrations that
                    // should have been moved into attila. Protected folders (attila, rome_2, schemas)
                    // are never touched. Cleanup failures are logged but never fail the update.
                    var protectedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "attila",
                        "rome_2",
                        "schemas"
                    };
                    foreach (var dir in Directory.GetDirectories(unitMappersRoot))
                    {
                        string dirName = Path.GetFileName(dir);
                        // Never delete protected folders or the user's custom mappers.
                        if (protectedFolders.Contains(dirName) || dirName.StartsWith("Custom", StringComparison.OrdinalIgnoreCase))
                            continue;
                        try
                        {
                            Logger.Log($"Cleaning up residual old structure folder: {dirName}");
                            await RetryActionAsync(() => Directory.Delete(dir, true), $"Delete residual folder {dirName}");
                        }
                        catch (Exception cleanupEx)
                        {
                            Logger.Log($"[WARNING] Could not delete residual folder '{dirName}': {cleanupEx.Message}");
                        }
                    }


                    // Migrate legacy flat units_cards_names folders (mappers packages may
                    // also ship loc folders under data\) after the merge/cleanup steps (C6).
                    await MigrateUnitsCardsNamesFolder(AppDomain.CurrentDomain.BaseDirectory.Replace(@"\data\updater", ""));
                    // Step 6: Clean up backup if update was successful
                    Logger.Log("Update successful, deleting backup.");
                    Directory.Delete(backupPath, true);

                    MessageBox.Show("Unit Mappers update completed successfully! The application will now restart.",
                                    "Update Successful",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Information);

                    Logger.Log("Update applied successfully.");
                    RestartApplication();
                }
                catch (System.IO.InvalidDataException ex)
                {
                    Logger.Log($"Error extracting update file (corrupt/incomplete ZIP or empty archive): {ex.ToString()}");
                    MessageBox.Show(
                        $"The downloaded update file is corrupt, incomplete, or empty. Please check your internet connection and try again.\n\nError: {ex.Message}",
                        "Crusader Conflicts: Update Failed",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error
                    );
                    if (File.Exists(updateFilePath))
                    {
                        try
                        {
                            File.Delete(updateFilePath);
                            Logger.Log($"Deleted corrupt update file: {updateFilePath}");
                        }
                        catch (Exception deleteEx)
                        {
                            Logger.Log($"Failed to delete corrupt update file '{updateFilePath}': {deleteEx.Message}");
                        }
                    }
                    RestartApplication(false); // Restart main app without updating version
                }
                catch (UnauthorizedAccessException uaEx)
                {
                    Logger.Log($"Access Denied Error during unit mappers update: {uaEx.ToString()}");
                    MessageBox.Show(
                        "The updater was blocked from modifying a file or directory.\n\n" +
                        "This is often caused by Antivirus software or Windows' 'Controlled Folder Access' feature.\n\n" +
                        "Please try the following:\n" +
                        "1. Run the main application as an Administrator.\n" +
                        "2. Add an exception for 'CrusaderConflicts.exe' and 'CWUpdater.exe' in your antivirus software.\n" +
                        "3. Temporarily disable 'Controlled Folder Access' in Windows Security settings.\n\n" +
                        $"Technical Details: {uaEx.Message}",
                        "Crusader Conflicts: Update Failed (Access Denied)",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error
                    );
                    Logger.Log("Rolling back to backup due to UnauthorizedAccessException.");
                    RestoreBackup(backupPath, unitMappersRoot);
                    this.Close();
                }
            }
            catch (IOException ioEx)
            {
                Logger.Log($"I/O Error during unit mappers update after multiple retries: {ioEx.ToString()}");
                MessageBox.Show(
                    "The updater could not access a file or directory because it is locked by another process.\n\n" +
                    "This is often caused by Antivirus software or a cloud sync client (like Dropbox, OneDrive, or MEGA).\n\n" +
                    "Please try the following:\n" +
                    "1. Temporarily pause your cloud sync client.\n" +
                    "2. Add an exception for 'CrusaderConflicts.exe' and 'CWUpdater.exe' in your antivirus software.\n" +
                    "3. Close any other programs that might be accessing the application folder and try again.\n\n" +
                    $"Technical Details: {ioEx.Message}",
                    "Crusader Conflicts: Update Failed (File Locked)",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                Logger.Log("Rolling back to backup due to IOException.");
                RestoreBackup(backupPath, unitMappersRoot);
                this.Close();
            }
            catch (Exception ex)
            {
                Logger.Log($"Error applying unit mappers update: {ex.ToString()}");
                MessageBox.Show($"Error applying update: {ex.Message}{ex.TargetSite}", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                Logger.Log("Rolling back to backup.");
                RestoreBackup(backupPath, unitMappersRoot);
                this.Close();
            }
            finally
            {
                if (Directory.Exists(tempDirectory))
                {
                    Directory.Delete(tempDirectory, true);
                }
            }
        }

        private void DeleteObsoleteFilesAndDirectories(string applicationPath, string tempDirectory)
        {
            Logger.Log("Starting deletion of obsolete files and directories.");
            string mainAppRoot = AppDomain.CurrentDomain.BaseDirectory.Replace(@"\data\updater", "");
            string updaterDir = Path.Combine(mainAppRoot, "data", "updater"); // This is the directory of the running updater

            // Delete obsolete files
            if (IsUnitMappers)
            {
                var existingFiles = Directory.GetFiles(applicationPath, "*", SearchOption.AllDirectories);
                var newFiles = Directory.GetFiles(tempDirectory, "*", SearchOption.AllDirectories);

                foreach (var file in existingFiles)
                {
                    string relativePath = file.Substring(applicationPath.Length + 1);
                    string correspondingNewFile = Path.Combine(tempDirectory, relativePath);

                    if (!File.Exists(correspondingNewFile))
                    {
                        // Explicitly check if the path is not a directory before attempting to delete as a file.
                        // This handles cases where Directory.GetFiles might unexpectedly return a directory-like path.
                        if (!Directory.Exists(file))
                        {
                            File.Delete(file);
                        }
                    }
                }

                // Delete obsolete directories recursively
                var existingDirs = Directory.GetDirectories(applicationPath, "*", SearchOption.AllDirectories);
                var newDirs = Directory.GetDirectories(tempDirectory, "*", SearchOption.AllDirectories).Select(d => d.Substring(tempDirectory.Length + 1)).ToHashSet();

                foreach (var dir in existingDirs.OrderByDescending(d => d.Length))
                {
                    if (!Directory.Exists(dir)) continue; // In case a parent was already deleted

                    string relativeDirPath = dir.Substring(applicationPath.Length + 1);
                    if (!newDirs.Contains(relativeDirPath))
                    {
                        Directory.Delete(dir, true);
                    }
                }
            }
            else if (!IsUnitMappers) // Application updater
            {
                string settingsDir = Path.Combine(applicationPath, "settings");
                string unitMappersDir = Path.Combine(applicationPath, "unit_mappers");
                string battleFilesDir = Path.Combine(applicationPath, "data", "attila_battle_files");
                string rome2BattleFilesDir = Path.Combine(applicationPath, "data", "rome_2_battle_files");
                string saveFileDataDir = Path.Combine(applicationPath, "data", "save_file_data");
                string unitsCardsNamesDir = Path.Combine(applicationPath, "data", "units_cards_names");

                var existingFiles = Directory.GetFiles(applicationPath, "*", SearchOption.AllDirectories);
                var newFiles = Directory.GetFiles(tempDirectory, "*", SearchOption.AllDirectories);

                foreach (var file in existingFiles)
                {
                    // Skip files within the updater, settings, and unit mappers directories to prevent accidental deletion
                    if (file.StartsWith(updaterDir, StringComparison.OrdinalIgnoreCase) ||
                        file.StartsWith(settingsDir, StringComparison.OrdinalIgnoreCase) ||
                        file.StartsWith(unitMappersDir, StringComparison.OrdinalIgnoreCase) ||
                        file.StartsWith(battleFilesDir, StringComparison.OrdinalIgnoreCase) ||
                        file.StartsWith(rome2BattleFilesDir, StringComparison.OrdinalIgnoreCase) ||
                        file.StartsWith(saveFileDataDir, StringComparison.OrdinalIgnoreCase) ||
                        file.StartsWith(unitsCardsNamesDir, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string relativePath = file.Substring(applicationPath.Length + 1);
                    string parentFolder = relativePath.Split(Path.DirectorySeparatorChar)[0];
                    relativePath = relativePath.Replace($"{parentFolder}{Path.DirectorySeparatorChar}", "");
                    string correspondingNewFile = Path.Combine(tempDirectory, relativePath);

                    if (!File.Exists(correspondingNewFile))
                    {
                        File.Delete(file);
                    }
                }

                // Delete empty and obsolete directories
                var existingDirs = Directory.GetDirectories(applicationPath, "*", SearchOption.AllDirectories);
                var newDirs = Directory.GetDirectories(tempDirectory, "*", SearchOption.AllDirectories).Select(d => d.Substring(tempDirectory.Length + 1)).ToHashSet();

                foreach (var dir in existingDirs.OrderByDescending(d => d.Length))
                {
                    // Skip the updater, settings, and unit_mappers directories
                    if (dir.StartsWith(updaterDir, StringComparison.OrdinalIgnoreCase) || updaterDir.StartsWith(dir, StringComparison.OrdinalIgnoreCase) ||
                        dir.StartsWith(settingsDir, StringComparison.OrdinalIgnoreCase) ||
                        dir.StartsWith(unitMappersDir, StringComparison.OrdinalIgnoreCase) ||
                        dir.StartsWith(battleFilesDir, StringComparison.OrdinalIgnoreCase) ||
                        dir.StartsWith(rome2BattleFilesDir, StringComparison.OrdinalIgnoreCase) ||
                        dir.StartsWith(saveFileDataDir, StringComparison.OrdinalIgnoreCase) ||
                        dir.StartsWith(unitsCardsNamesDir, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string relativeDirPath = dir.Substring(applicationPath.Length + 1);
                    string parentFolder = relativeDirPath.Split(Path.DirectorySeparatorChar)[0];
                    relativeDirPath = relativeDirPath.Replace($"{parentFolder}{Path.DirectorySeparatorChar}", "");

                    if (!newDirs.Contains(relativeDirPath) && !Directory.GetFiles(dir).Any() && !Directory.GetDirectories(dir).Any())
                    {
                        Directory.Delete(dir, true);
                    }
                }
            }
            Logger.Log("Finished deletion of obsolete files and directories.");

        }



        // Packaging note (C8): future app/mappers packages should ship
        // data\units_cards_names\{game}\{mapper}\ directly; this migration exists
        // only for pre-existing installs with a legacy flat units_cards_names layout.
        // No backup/rollback here: ApplyUpdate/ApplyUnitMappersUpdate already take a
        // full app_backup before touching anything, and RestoreBackup covers failure.
        private async Task MigrateUnitsCardsNamesFolder(string mainAppRoot)
        {
            string unitsCardsNamesRoot = Path.Combine(mainAppRoot, "data", "units_cards_names");
            string attilaDir = Path.Combine(unitsCardsNamesRoot, "attila");
            string rome2Dir = Path.Combine(unitsCardsNamesRoot, "rome_2");

            // Idempotent guard: once attila/ exists the migration has already run.
            if (Directory.Exists(attilaDir))
            {
                Logger.Log("units_cards_names migration already completed. Skipping.");
                return;
            }

            if (!Directory.Exists(unitsCardsNamesRoot))
            {
                Logger.Log("units_cards_names directory not found. Nothing to migrate.");
                return;
            }

            Logger.Log("Checking for legacy flat units_cards_names structure...");

            var legacySubdirs = Directory.GetDirectories(unitsCardsNamesRoot)
                .Select(d => Path.GetFileName(d))
                .Where(name => !name.Equals("attila", StringComparison.OrdinalIgnoreCase)
                            && !name.Equals("rome_2", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (!legacySubdirs.Any())
            {
                Logger.Log("No legacy flat units_cards_names folders found. Migration not needed.");
                Directory.CreateDirectory(attilaDir);
                Directory.CreateDirectory(rome2Dir);
                return;
            }

            Logger.Log($"Legacy flat units_cards_names structure detected with {legacySubdirs.Count} folder(s). Starting migration...");

            Directory.CreateDirectory(attilaDir);
            Directory.CreateDirectory(rome2Dir);

            foreach (var subdirName in legacySubdirs)
            {
                string sourcePath = Path.Combine(unitsCardsNamesRoot, subdirName);
                string destPath = Path.Combine(attilaDir, subdirName);

                if (Directory.Exists(destPath))
                {
                    Logger.Log($"Destination '{destPath}' already exists. Skipping '{subdirName}'.");
                    continue;
                }

                Logger.Log($"Migrating '{subdirName}' into attila\\.");
                await RetryActionAsync(() => MoveDirectoryCrossVolume(sourcePath, destPath), $"Migrate units_cards_names {subdirName}");
            }

            Logger.Log("units_cards_names migration complete.");
        }
        //

        private void BackupApplicationFiles(string applicationPath, string backupPath)
        {
            Logger.Log($"Backing up from '{applicationPath}' to '{backupPath}'.");
            if (Directory.Exists(backupPath))
            {
                Directory.Delete(backupPath, true);  // Ensure the backup directory is clean
            }

            Directory.CreateDirectory(backupPath);

            string normalizedAppPath = applicationPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

            foreach (string dirPath in Directory.GetDirectories(applicationPath, "*", SearchOption.AllDirectories))
            {
                string relativePath = dirPath.Substring(normalizedAppPath.Length);
                Directory.CreateDirectory(Path.Combine(backupPath, relativePath));
            }

            foreach (string filePath in Directory.GetFiles(applicationPath, "*.*", SearchOption.AllDirectories))
            {
                try
                {
                    FileAttributes attributes = File.GetAttributes(filePath);
                    if (attributes.HasFlag(FileAttributes.ReadOnly))
                    {
                        File.SetAttributes(filePath, attributes & ~FileAttributes.ReadOnly);
                        Logger.Log($"Removed read-only attribute from: {filePath}");
                    }
                }
                catch (Exception ex)
                {
                    Logger.Log($"Warning: Failed to remove read-only attribute from '{filePath}'. {ex.Message}");
                }

                string relativePath = filePath.Substring(normalizedAppPath.Length);
                string destinationPath = Path.Combine(backupPath, relativePath);
                File.Copy(filePath, destinationPath, true);
            }
            Logger.Log("Backup complete.");
        }

        private void MoveDirectoryCrossVolume(string sourceDir, string destDir)
        {
            Logger.Log($"Performing cross-volume move from '{sourceDir}' to '{destDir}'.");

            // Ensure the root destination directory exists.
            Directory.CreateDirectory(destDir);

            // Normalize path to ensure it has a trailing slash for correct relative path calculation.
            string normalizedSource = sourceDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

            // Copy all the files and create subdirectories as needed.
            foreach (string sourceFile in Directory.GetFiles(normalizedSource, "*.*", SearchOption.AllDirectories))
            {
                // Get the relative path of the file.
                string relativePath = sourceFile.Substring(normalizedSource.Length);

                // Create the full destination path.
                string destFile = Path.Combine(destDir, relativePath);

                // Ensure the destination directory for the file exists.
                string destSubDir = Path.GetDirectoryName(destFile)!;
                if (destSubDir != null && !Directory.Exists(destSubDir))
                    Directory.CreateDirectory(destSubDir!);

                // Copy the file.
                File.Copy(sourceFile, destFile, true);
            }

            // Delete the source directory
            Directory.Delete(sourceDir, true);
            Logger.Log("Cross-volume move complete.");
        }

        private void CopyDirectoryContents(string sourceDir, string destDir)
        {
            Logger.Log($"Merging directory contents from '{sourceDir}' to '{destDir}'.");

            string normalizedSource = sourceDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            Directory.CreateDirectory(destDir);

            foreach (string dirPath in Directory.GetDirectories(normalizedSource, "*", SearchOption.AllDirectories))
            {
                string relativePath = dirPath.Substring(normalizedSource.Length + 1);
                Directory.CreateDirectory(Path.Combine(destDir, relativePath));
            }

            foreach (string filePath in Directory.GetFiles(normalizedSource, "*", SearchOption.AllDirectories))
            {
                string relativePath = filePath.Substring(normalizedSource.Length + 1);
                string destinationPath = Path.Combine(destDir, relativePath);
                string? destinationDir = Path.GetDirectoryName(destinationPath);
                if (!string.IsNullOrEmpty(destinationDir) && !Directory.Exists(destinationDir))
                {
                    Directory.CreateDirectory(destinationDir);
                }
                File.Copy(filePath, destinationPath, true);
            }
        }

        private void RestoreBackup(string backupPath, string applicationPath)
        {
            Logger.Log($"Restoring backup from '{backupPath}' to '{applicationPath}'.");
            string mainAppRoot = AppDomain.CurrentDomain.BaseDirectory.Replace(@"\data\updater", "");
            string updaterDir = Path.Combine(mainAppRoot, "data", "updater"); // This is the directory of the running updater

            if (Directory.Exists(applicationPath))
            {
                // Delete all files in applicationPath, except those within the updater directory
                foreach (var file in Directory.GetFiles(applicationPath, "*", SearchOption.AllDirectories))
                {
                    if (!file.StartsWith(updaterDir, StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(file); }
                        catch (Exception ex) { Logger.Log($"Warning: Could not delete file '{file}' during rollback: {ex.Message}"); }
                    }
                }

                // Delete all directories in applicationPath, except the updater directory itself or its parents
                // Iterate in reverse order of length to delete deepest directories first
                foreach (var dir in Directory.GetDirectories(applicationPath, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
                {
                    // Skip the updater directory itself or any directory within its hierarchy (parent, self, or child)
                    if (!dir.StartsWith(updaterDir, StringComparison.OrdinalIgnoreCase) && !updaterDir.StartsWith(dir, StringComparison.OrdinalIgnoreCase))
                    {
                        try { Directory.Delete(dir, true); }
                        catch (Exception ex) { Logger.Log($"Warning: Could not delete directory '{dir}' during rollback: {ex.Message}"); }
                    }
                }
            }
            // Ensure the applicationPath exists (it might have been partially deleted)
            Directory.CreateDirectory(applicationPath);

            string normalizedBackupPath = backupPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

            foreach (var dirPath in Directory.GetDirectories(backupPath, "*", SearchOption.AllDirectories))
            {
                string relativePath = dirPath.Substring(normalizedBackupPath.Length);
                Directory.CreateDirectory(Path.Combine(applicationPath, relativePath));
            }

            foreach (var filePath in Directory.GetFiles(backupPath, "*.*", SearchOption.AllDirectories))
            {
                string relativePath = filePath.Substring(normalizedBackupPath.Length);
                string destinationPath = Path.Combine(applicationPath, relativePath);
                File.Copy(filePath, destinationPath, true);
            }
            Logger.Log("Restore complete.");
        }

        public void RestartApplication(bool updateVersionFile = true)
        {
            Logger.Log("Restarting application.");

            if (!IsUnitMappers)
            {
                //Update application .txt file version
                if (updateVersionFile)
                {
                    string version_path = Path.Combine(Directory.GetCurrentDirectory(), "app_version.txt");
                    Logger.Log($"Updating app version file: {version_path} to version {UpdateVersion}");
                    if (UpdateVersion != null) // Added null check for UpdateVersion
                    {
                        File.WriteAllText(version_path, $"version=\"{UpdateVersion}\"");
                    }
                    else
                    {
                        Logger.Log("UpdateVersion is null. Cannot write app version file.");
                    }
                }
            }
            else if (IsUnitMappers)
            {
                //Update unit mappers .txt file version
                if (updateVersionFile)
                {
                    string gameType = "attila";
                    string tempDirectory = Path.Combine(Path.GetTempPath(), "update");
                    string gameFilePath = Path.Combine(tempDirectory, "game.txt");
                    if (File.Exists(gameFilePath))
                    {
                        string content = File.ReadAllText(gameFilePath).Trim();
                        if (content.Equals("rome_2", StringComparison.OrdinalIgnoreCase))
                        {
                            gameType = "rome_2";
                        }
                    }
                    string version_path = Path.Combine(Directory.GetCurrentDirectory(), $"um_version.txt");
                    Logger.Log($"Updating unit mappers version file: {version_path} to version {UpdateVersion}");
                    if (UpdateVersion != null) // Added null check for UpdateVersion
                    {
                        File.WriteAllText(version_path, $"version=\"{UpdateVersion}\"");
                    }
                    else
                    {
                        Logger.Log("UpdateVersion is null. Cannot write unit mappers version file.");
                    }
                }
            }

            //Reopen CW
            Logger.Log("Starting main application.");
            string? executable = GetCrusaderWarsExecutable(); // Changed to nullable
            if (executable != null)
            {
                Process.Start(new ProcessStartInfo(executable) { UseShellExecute = true });
            }
            else
            {
                Logger.Log("No executable found to start.");
            }

            //Close Updater
            Logger.Log("Closing updater.");
            Environment.Exit(0);
        }

        private void btnSkip_Click(object sender, EventArgs e)
        {
            Logger.Log("Update skipped by user.");
            if (!string.IsNullOrEmpty(UpdateVersion))
            {
                try
                {
                    string currentDir = AppDomain.CurrentDomain.BaseDirectory.Replace(@"\data\updater", "");
                    string skipFileName = IsUnitMappers ? "um_skipped_version.txt" : "app_skipped_version.txt";
                    string skipFilePath = Path.Combine(currentDir, skipFileName);
                    File.WriteAllText(skipFilePath, UpdateVersion);
                    Logger.Log($"Wrote skipped version {UpdateVersion} to {skipFilePath}");
                }
                catch (Exception ex)
                {
                    Logger.Log($"Error writing skipped version file: {ex.Message}");
                }
            }
            RestartApplication(false);
        }


        private async Task<bool> VerifyUpdatePackage(string filePath, string downloadUrl)
        {
            // Compute the actual SHA-256 hash of the downloaded file
            string actualHash;
            using (var sha256 = SHA256.Create())
            {
                using (var stream = File.OpenRead(filePath))
                {
                    var hash = await Task.Run(() => sha256.ComputeHash(stream));
                    actualHash = BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
                }
            }

            // Primary: get expected hash from GitHub Releases API asset digest field
            string? expectedHash = await GetDigestFromGitHubApiAsync(downloadUrl);

            // Fallback: .sha256 sidecar file
            if (string.IsNullOrEmpty(expectedHash))
            {
                expectedHash = await GetHashFromSidecarAsync(downloadUrl);
            }

            if (string.IsNullOrEmpty(expectedHash))
            {
                Logger.Log("Could not obtain expected hash from GitHub API or sidecar file.");
                return false; // Fail safe
            }

            Logger.Log($"Comparing Hashes. Expected: {expectedHash}, Actual: {actualHash}");
            return expectedHash.Equals(actualHash, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Queries the GitHub Releases API for the release containing the download URL,
        /// finds the matching asset, and returns its sha256 digest (hex only).
        /// Returns null if the URL is not a GitHub release download URL or the API call fails.
        /// </summary>
        private async Task<string?> GetDigestFromGitHubApiAsync(string downloadUrl)
        {
            try
            {
                // Parse: https://github.com/{owner}/{repo}/releases/download/{tag}/{assetName}
                var uri = new Uri(downloadUrl);
                string[] segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
                // Expected: owner, repo, releases, download, tag, assetName
                if (segments.Length < 6 ||
                    !segments[2].Equals("releases", StringComparison.OrdinalIgnoreCase) ||
                    !segments[3].Equals("download", StringComparison.OrdinalIgnoreCase))
                {
                    Logger.Log($"Download URL is not a GitHub release download URL: {downloadUrl}");
                    return null;
                }

                string owner = segments[0];
                string repo = segments[1];
                string tag = Uri.UnescapeDataString(segments[4]);
                string assetName = string.Join("/", segments.Skip(5).Select(Uri.UnescapeDataString));

                string apiUrl = $"https://api.github.com/repos/{owner}/{repo}/releases/tags/{Uri.EscapeDataString(tag)}";
                Logger.Log($"Querying GitHub API for asset digest: {apiUrl}");

                using (var request = new HttpRequestMessage(HttpMethod.Get, apiUrl))
                {
                    request.Headers.Add("User-Agent", "CWUpdater");
                    request.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

                    using (var response = await httpClient.SendAsync(request).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode)
                        {
                            Logger.Log($"GitHub API returned {response.StatusCode} for {apiUrl}");
                            return null;
                        }

                        string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        using (JsonDocument doc = JsonDocument.Parse(json))
                        {
                            if (!doc.RootElement.TryGetProperty("assets", out JsonElement assets) ||
                                assets.ValueKind != JsonValueKind.Array)
                            {
                                Logger.Log("GitHub API response has no 'assets' array.");
                                return null;
                            }

                            foreach (var asset in assets.EnumerateArray())
                            {
                                if (!asset.TryGetProperty("name", out JsonElement nameEl)) continue;
                                string? name = nameEl.GetString();
                                if (name == null || !name.Equals(assetName, StringComparison.OrdinalIgnoreCase)) continue;

                                if (asset.TryGetProperty("digest", out JsonElement digestEl))
                                {
                                    string? digest = digestEl.GetString();
                                    if (!string.IsNullOrEmpty(digest) &&
                                        digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                                    {
                                        string hex = digest.Substring(7).Trim().ToLowerInvariant();
                                        Logger.Log($"Got digest from GitHub API for '{assetName}': sha256:{hex}");
                                        return hex;
                                    }
                                }
                                Logger.Log($"Asset '{assetName}' found but has no sha256 digest field.");
                                return null;
                            }

                            Logger.Log($"Asset '{assetName}' not found in release assets.");
                            return null;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"Error getting digest from GitHub API: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Fallback: downloads the .sha256 sidecar file next to the asset and returns the hex hash.
        /// </summary>
        private async Task<string?> GetHashFromSidecarAsync(string downloadUrl)
        {
            try
            {
                string hashUrl = downloadUrl + ".sha256";
                Logger.Log($"Falling back to sidecar hash file: {hashUrl}");
                string expectedHash = await httpClient.GetStringAsync(hashUrl).ConfigureAwait(false);
                expectedHash = expectedHash.Trim();

                if (expectedHash.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                {
                    expectedHash = expectedHash.Substring(7);
                }
                return expectedHash.ToLowerInvariant();
            }
            catch (Exception ex)
            {
                Logger.Log($"Error getting hash from sidecar file: {ex.Message}");
                return null;
            }
        }


        private bool IsNewerUpdater(string newUpdaterPath, string currentUpdaterPath)
        {
            try
            {
                var newVersionInfo = FileVersionInfo.GetVersionInfo(newUpdaterPath);
                var currentVersionInfo = FileVersionInfo.GetVersionInfo(currentUpdaterPath);

                // FileVersion can be null or empty, handle this gracefully
                if (string.IsNullOrEmpty(newVersionInfo.FileVersion) || string.IsNullOrEmpty(currentVersionInfo.FileVersion))
                {
                    Logger.Log("Could not retrieve file version from one or both updaters. Cannot compare versions.");
                    return false;
                }

                var newVersion = new Version(newVersionInfo.FileVersion);
                var currentVersion = new Version(currentVersionInfo.FileVersion);

                Logger.Log($"Comparing updater versions. New: {newVersion}, Current: {currentVersion}");

                return newVersion > currentVersion;
            }
            catch (Exception ex)
            {
                Logger.Log($"Error comparing updater versions: {ex.Message}");
                return false; // Fail safe, don't attempt self-update if comparison fails
            }
        }

        //
        //  UI CLIENT MOVEMENT
        //
        Point mouseOffset;
        private void AutoUpdater_MouseDown(object sender, MouseEventArgs e)
        {
            mouseOffset = new Point(-e.X, -e.Y);
        }

        private void AutoUpdater_MouseMove(object sender, MouseEventArgs e)
        {
            // Move the form when the left mouse button is down
            if (e.Button == MouseButtons.Left)
            {
                Point mousePos = Control.MousePosition;
                mousePos.Offset(mouseOffset.X, mouseOffset.Y);
                Location = mousePos;
            }
        }
    }
}
