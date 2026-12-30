using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
// claudes plan on dis one
namespace GorillaComputer.Tools
{
    internal static class UpdateChecker
    {
        private static readonly string MonkeForgeModApiUrl =
            $"https://monkeforge.org/api/v1/mods/{Uri.EscapeDataString(Constants.GUID)}";

        private const string AllowedDownloadPrefix = "https://monkeforge.org/api/v1/downloads/";
        private const string GorillaLibReleasesApiUrl = "https://api.github.com/repos/GorillaTagModdingHub/GorillaLibrary/releases/latest";
        private const string AllowedGorillaLibDownloadPrefix = "https://github.com/GorillaTagModdingHub/GorillaLibrary/releases/download/";

        private static readonly HttpClient Http = CreateHttpClient();
        private static string _downloadUrl;
        private static string _downloadKind;
        private static string _downloadFilename;
        private static string _expectedSha256;

        private static string _gorillaLibMainUrl;
        private static string _gorillaLibWardrobeUrl;
        private static string _gorillaLibDir;

        public static string LatestVersion { get; private set; }
        public static bool IsOutdated { get; private set; }
        public static bool IsUpdating { get; private set; }
        public static bool UpdateCompleted { get; private set; }
        public static string StatusMessage { get; private set; }

        public static string GorillaLibLatestVersion { get; private set; }
        public static bool GorillaLibMissing { get; private set; }
        public static bool GorillaLibOutdated { get; private set; }
        public static bool IsUpdatingGorillaLib { get; private set; }
        public static bool GorillaLibUpdateCompleted { get; private set; }
        public static string GorillaLibStatusMessage { get; private set; }

        public static bool IsGorillaLibInstalled => GetGorillaLibInfo(out _, out _);

        public static bool AnyUpdateAvailable =>
            (IsOutdated && !UpdateCompleted) || ((GorillaLibOutdated || GorillaLibMissing) && !GorillaLibUpdateCompleted);

        public static bool HasAnyUpdateBanner => IsOutdated || GorillaLibOutdated || GorillaLibMissing;

        public static event Action OnStateChanged;

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(20)
            };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", $"MonkeOS/{Constants.Version}");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
            return client;
        }

        private static bool IsValidMonkeForgeDownloadUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            if (!url.StartsWith(AllowedDownloadPrefix, StringComparison.OrdinalIgnoreCase)) return false;
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri)) return false;
            return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(uri.Host, "monkeforge.org", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetPluginDirectory()
        {
            try
            {
                string loc = typeof(Plugin).Assembly.Location;
                return string.IsNullOrEmpty(loc) ? null : Path.GetDirectoryName(loc);
            }
            catch
            {
                return null;
            }
        }

        private static void NotifyStateChanged()
        {
            try
            {
                OnStateChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Logging.Warning($"[UpdateChecker] StateChanged callback error: {ex.Message}");
            }
        }

        private static bool IsValidGorillaLibDownloadUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            if (!url.StartsWith(AllowedGorillaLibDownloadPrefix, StringComparison.OrdinalIgnoreCase)) return false;
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri)) return false;
            return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase);
        }

        private static bool GetGorillaLibInfo(out Version currentVersion, out string directory)
        {
            currentVersion = null;
            directory = null;

            try
            {
                foreach (var info in BepInEx.Bootstrap.Chainloader.PluginInfos.Values)
                {
                    if (info?.Metadata == null) continue;
                    string name = info.Metadata.Name ?? string.Empty;
                    string guid = info.Metadata.GUID ?? string.Empty;
                    if (string.Equals(name, "GorillaLibrary", StringComparison.OrdinalIgnoreCase) ||
                        guid.IndexOf("gorillalibrary", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        currentVersion = info.Metadata.Version;
                        directory = string.IsNullOrEmpty(info.Location) ? null : Path.GetDirectoryName(info.Location);
                        if (currentVersion != null && !string.IsNullOrEmpty(directory))
                            return true;
                    }
                }
            }
            catch { }

            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var asmName = asm.GetName();
                    if (string.Equals(asmName.Name, "GorillaLibrary", StringComparison.OrdinalIgnoreCase))
                    {
                        currentVersion = asmName.Version;
                        directory = string.IsNullOrEmpty(asm.Location) ? null : Path.GetDirectoryName(asm.Location);
                        if (currentVersion != null && !string.IsNullOrEmpty(directory))
                            return true;
                    }
                }
            }
            catch { }

            return false;
        }

        public static void CleanupOldFiles()
        {
            string dir = GetPluginDirectory();
            CleanupOldFilesInDirectory(dir);

            if (GetGorillaLibInfo(out _, out string libDir) &&
                !string.Equals(libDir, dir, StringComparison.OrdinalIgnoreCase))
            {
                CleanupOldFilesInDirectory(libDir);
            }
        }

        private static void CleanupOldFilesInDirectory(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

                foreach (string oldFile in Directory.GetFiles(dir, "*.old", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        File.Delete(oldFile);
                        Logging.Info($"[UpdateChecker] Cleaned up old file: {Path.GetFileName(oldFile)}");
                    }
                    catch (Exception ex)
                    {
                        Logging.Warning($"[UpdateChecker] Could not delete {Path.GetFileName(oldFile)}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Logging.Warning($"[UpdateChecker] Cleanup error: {ex.Message}");
            }
        }

        public static async Task CheckForUpdatesAsync()
        {
            try
            {
                string json = await Http.GetStringAsync(MonkeForgeModApiUrl);
                if (string.IsNullOrEmpty(json)) return;

                var root = JObject.Parse(json);
                string guid = root["guid"]?.ToString()?.Trim();
                if (!string.Equals(guid, Constants.GUID, StringComparison.OrdinalIgnoreCase))
                    return;

                var releases = root["releases"] as JArray;
                var latestRelease = releases?.FirstOrDefault();

                string rawVersion = latestRelease?["version"]?.ToString()?.Trim()
                                 ?? root["current_version"]?.ToString()?.Trim();
                if (string.IsNullOrEmpty(rawVersion)) return;

                string latestStr = rawVersion.TrimStart('v', 'V');
                if (!Version.TryParse(latestStr, out Version latestVer) ||
                    !Version.TryParse(Constants.Version, out Version currentVer))
                {
                    return;
                }

                if (latestVer <= currentVer) return;

                var dlList = latestRelease?["downloads_by_loader"]?["bepinex5"] as JArray
                          ?? latestRelease?["downloads"] as JArray;
                if (dlList == null || dlList.Count == 0) return;

                JToken chosen = dlList.FirstOrDefault(d =>
                    string.Equals(d["loader"]?.ToString(), "bepinex5", StringComparison.OrdinalIgnoreCase))
                    ?? dlList.FirstOrDefault();

                string url = chosen?["url"]?.ToString()?.Trim();
                if (!IsValidMonkeForgeDownloadUrl(url)) return;

                LatestVersion = latestStr;
                _downloadUrl = url;
                _downloadKind = chosen?["kind"]?.ToString()?.Trim();
                _downloadFilename = chosen?["filename"]?.ToString()?.Trim();
                _expectedSha256 = chosen?["sha256"]?.ToString()?.Trim();
                IsOutdated = true;

                Logging.Info($"[UpdateChecker] MonkeForge update available: v{LatestVersion} (current v{Constants.Version})");
                NotifyStateChanged();
            }
            catch (Exception ex)
            {
                Logging.Warning($"[UpdateChecker] MonkeForge version check skipped: {ex.Message}");
            }
        }

        public static async Task DownloadAndInstallUpdateAsync()
        {
            if (IsUpdating || UpdateCompleted) return;
            if (!IsValidMonkeForgeDownloadUrl(_downloadUrl))
            {
                StatusMessage = "Update failed! Invalid download URL.";
                NotifyStateChanged();
                return;
            }

            string pluginDir = GetPluginDirectory();
            if (string.IsNullOrEmpty(pluginDir) || !Directory.Exists(pluginDir))
            {
                StatusMessage = "Update failed! Plugin folder not found.";
                NotifyStateChanged();
                return;
            }

            IsUpdating = true;
            StatusMessage = "Downloading v" + LatestVersion + "...";
            NotifyStateChanged();

            try
            {
                byte[] payload = await Http.GetByteArrayAsync(_downloadUrl);
                if (payload == null || payload.Length == 0)
                    throw new InvalidDataException("Downloaded update file is empty.");

                if (!string.IsNullOrEmpty(_expectedSha256))
                {
                    using var sha = SHA256.Create();
                    string actualHash = BitConverter.ToString(sha.ComputeHash(payload)).Replace("-", "");
                    if (!string.Equals(actualHash, _expectedSha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Downloaded file checksum mismatch.");
                }

                bool isZip = string.Equals(_downloadKind, "zip", StringComparison.OrdinalIgnoreCase)
                          || (!string.IsNullOrEmpty(_downloadFilename) && _downloadFilename.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                          || (payload.Length >= 4 && payload[0] == 0x50 && payload[1] == 0x4B && payload[2] == 0x03 && payload[3] == 0x04);

                if (isZip)
                {
                    bool extractedMainDll = false;

                    using (var ms = new MemoryStream(payload))
                    using (var archive = new ZipArchive(ms, ZipArchiveMode.Read))
                    {
                        foreach (var entry in archive.Entries)
                        {
                            string fileName = Path.GetFileName(entry.FullName);
                            if (string.IsNullOrEmpty(fileName)) continue;

                            bool isMainDll = string.Equals(fileName, "MonkeOS.dll", StringComparison.OrdinalIgnoreCase);
                            bool isCosmeticsDll = string.Equals(fileName, "CustomCosmetics.dll", StringComparison.OrdinalIgnoreCase);
                            if (!isMainDll && !isCosmeticsDll) continue;

                            string targetFileName = isMainDll ? "MonkeOS.dll" : "CustomCosmetics.dll";
                            string targetPath = Path.Combine(pluginDir, targetFileName);
                            SwapAndWriteStream(targetPath, entry.Open());

                            if (isMainDll) extractedMainDll = true;
                        }
                    }

                    if (!extractedMainDll)
                        throw new InvalidDataException("Release archive did not contain MonkeOS.dll.");
                }
                else
                {
                    string targetPath = Path.Combine(pluginDir, "MonkeOS.dll");
                    using var ms = new MemoryStream(payload);
                    SwapAndWriteStream(targetPath, ms);
                }

                IsUpdating = false;
                UpdateCompleted = true;
                StatusMessage = $"Update v{LatestVersion} installed! Restart Gorilla Tag.";
                Logging.Info($"[UpdateChecker] Installed MonkeOS v{LatestVersion} from MonkeForge successfully.");
                NotifyStateChanged();
            }
            catch (Exception ex)
            {
                Logging.Error($"[UpdateChecker] Update failed: {ex}");
                IsUpdating = false;
                StatusMessage = "Update failed! Try again or update manually.";
                NotifyStateChanged();
            }
        }

        private static void SwapAndWriteStream(string targetPath, Stream sourceStream)
        {
            using (sourceStream)
            {
                string oldPath = targetPath + ".old";
                if (File.Exists(targetPath))
                {
                    if (File.Exists(oldPath))
                        File.Delete(oldPath);
                    File.Move(targetPath, oldPath);
                }

                using var fileStream = File.Create(targetPath);
                sourceStream.CopyTo(fileStream);
            }
        }

        public static async Task CheckForGorillaLibUpdatesAsync()
        {
            try
            {
                bool installed = GetGorillaLibInfo(out Version currentVer, out string libDir);

                string json = await Http.GetStringAsync(GorillaLibReleasesApiUrl);
                if (string.IsNullOrEmpty(json)) return;

                var root = JObject.Parse(json);
                string rawTag = root["tag_name"]?.ToString()?.Trim();
                if (string.IsNullOrEmpty(rawTag)) return;

                string latestStr = rawTag.TrimStart('v', 'V');
                if (!Version.TryParse(latestStr, out Version latestVer))
                    return;

                if (installed && currentVer != null && latestVer <= currentVer)
                    return;

                var assets = root["assets"] as JArray;
                if (assets == null || assets.Count == 0) return;

                string mainUrl = null;
                string wardrobeUrl = null;
                foreach (var asset in assets)
                {
                    string assetName = asset["name"]?.ToString()?.Trim();
                    string url = asset["browser_download_url"]?.ToString()?.Trim();
                    if (!IsValidGorillaLibDownloadUrl(url)) continue;

                    if (string.Equals(assetName, "GorillaLibrary.dll", StringComparison.OrdinalIgnoreCase))
                        mainUrl = url;
                    else if (string.Equals(assetName, "GorillaLibrary.Wardrobe.dll", StringComparison.OrdinalIgnoreCase))
                        wardrobeUrl = url;
                }

                if (string.IsNullOrEmpty(mainUrl)) return;

                _gorillaLibMainUrl = mainUrl;
                _gorillaLibWardrobeUrl = wardrobeUrl;
                _gorillaLibDir = installed && !string.IsNullOrEmpty(libDir)
                    ? libDir
                    : Path.Combine(BepInEx.Paths.PluginPath, "GorillaLibrary");
                GorillaLibLatestVersion = latestStr;
                GorillaLibMissing = !installed;
                GorillaLibOutdated = true;

                Logging.Info(GorillaLibMissing
                    ? $"[UpdateChecker] GorillaLibrary is not installed (latest v{GorillaLibLatestVersion})."
                    : $"[UpdateChecker] GorillaLibrary update available: v{GorillaLibLatestVersion} (current v{currentVer})");
                NotifyStateChanged();
            }
            catch (Exception ex)
            {
                Logging.Warning($"[UpdateChecker] GorillaLibrary version check skipped: {ex.Message}");
            }
        }

        public static async Task DownloadAndInstallGorillaLibUpdateAsync()
        {
            if (IsUpdatingGorillaLib || GorillaLibUpdateCompleted) return;
            if (!IsValidGorillaLibDownloadUrl(_gorillaLibMainUrl))
            {
                GorillaLibStatusMessage = "GorillaLibrary install failed! Invalid download URL.";
                NotifyStateChanged();
                return;
            }

            if (string.IsNullOrEmpty(_gorillaLibDir))
            {
                GorillaLibStatusMessage = "GorillaLibrary install failed! Plugin folder not found.";
                NotifyStateChanged();
                return;
            }

            try
            {
                Directory.CreateDirectory(_gorillaLibDir);
            }
            catch (Exception ex)
            {
                GorillaLibStatusMessage = $"GorillaLibrary install failed! {ex.Message}";
                NotifyStateChanged();
                return;
            }

            IsUpdatingGorillaLib = true;
            GorillaLibStatusMessage = "Downloading GorillaLibrary v" + GorillaLibLatestVersion + "...";
            NotifyStateChanged();

            try
            {
                byte[] mainBytes = await Http.GetByteArrayAsync(_gorillaLibMainUrl);
                if (mainBytes == null || mainBytes.Length == 0)
                    throw new InvalidDataException("Downloaded GorillaLibrary.dll is empty.");

                using (var ms = new MemoryStream(mainBytes))
                {
                    SwapAndWriteStream(Path.Combine(_gorillaLibDir, "GorillaLibrary.dll"), ms);
                }

                if (IsValidGorillaLibDownloadUrl(_gorillaLibWardrobeUrl))
                {
                    byte[] wardrobeBytes = await Http.GetByteArrayAsync(_gorillaLibWardrobeUrl);
                    if (wardrobeBytes != null && wardrobeBytes.Length > 0)
                    {
                        using var msWardrobe = new MemoryStream(wardrobeBytes);
                        SwapAndWriteStream(Path.Combine(_gorillaLibDir, "GorillaLibrary.Wardrobe.dll"), msWardrobe);
                    }
                }

                IsUpdatingGorillaLib = false;
                GorillaLibUpdateCompleted = true;
                GorillaLibStatusMessage = $"GorillaLibrary v{GorillaLibLatestVersion} installed! Restart Gorilla Tag.";
                Logging.Info($"[UpdateChecker] Installed GorillaLibrary v{GorillaLibLatestVersion} from GitHub successfully.");
                NotifyStateChanged();
            }
            catch (Exception ex)
            {
                Logging.Error($"[UpdateChecker] GorillaLibrary update failed: {ex}");
                IsUpdatingGorillaLib = false;
                GorillaLibStatusMessage = "GorillaLibrary update failed! Try again or update manually.";
                NotifyStateChanged();
            }
        }
    }
}
