using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Mono.Cecil;
using UnityEngine;

namespace LiveModReloader
{
    /// <summary>
    /// Live BepInEx mod hot-reloader for Valheim development, live testing, and GIF iteration.
    /// - Loads DLLs from BepInEx/scripts/ via in-memory byte[] + Mono.Cecil assembly rename so files are NEVER locked on disk.
    /// - Synchronously unloads previous plugin GameObjects (DestroyImmediate -> OnDestroy) + Harmony.UnpatchID before loading new code.
    /// - Updates Chainloader.PluginInfos so ConfigurationManager (F1) stays live-synced across reloads.
    /// - Supports manual hotkey (F6), optional file-change auto-reload, and automated .reload trigger file with .reload_status.json output.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class LiveModReloaderPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.livemodreloader";
        public const string PluginName = "Live Mod Reloader";
        public const string PluginVersion = "1.0.0";

        private ConfigEntry<KeyCode> _reloadKey;
        private ConfigEntry<bool> _autoReloadOnChange;
        private ConfigEntry<bool> _loadOnStartup;

        private string _scriptsDir;
        private string _triggerFile;
        private string _statusFile;

        private readonly HashSet<string> _chainloaderGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, LoadedScriptEntry> _loaded = new Dictionary<string, LoadedScriptEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DateTime> _lastWriteTimes = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        private int _generation;
        private float _nextPollTime;
        private float _pendingAutoReloadAt = -1f;
        private readonly HashSet<string> _pendingAutoFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static LiveModReloaderPlugin Instance { get; private set; }

        private sealed class LoadedScriptEntry
        {
            public string FileName;
            public string FullPath;
            public GameObject Holder;
            public Assembly Assembly;
            public List<string> Guids = new List<string>();
            public List<string> LogSourceNames = new List<string>();
            public List<string> PluginSummaries = new List<string>();
        }

        private void Awake()
        {
            Instance = this;

            _reloadKey = Config.Bind("General", "ReloadKey", KeyCode.F6,
                "Press to hot-reload all DLLs in BepInEx/scripts/ without restarting Valheim.");
            _autoReloadOnChange = Config.Bind("General", "AutoReloadOnChange", false,
                "Automatically hot-reload a DLL in BepInEx/scripts/ shortly after it is rebuilt/overwritten.");
            _loadOnStartup = Config.Bind("General", "LoadOnStartup", true,
                "Load all DLLs in BepInEx/scripts/ when the game starts.");

            _scriptsDir = Path.Combine(Paths.BepInExRootPath, "scripts");
            _triggerFile = Path.Combine(_scriptsDir, ".reload");
            _statusFile = Path.Combine(_scriptsDir, ".reload_status.json");

            Directory.CreateDirectory(_scriptsDir);

            // Snapshot GUIDs already owned by Chainloader (BepInEx/plugins/) so we never double-patch them
            foreach (string guid in Chainloader.PluginInfos.Keys)
                _chainloaderGuids.Add(guid);
            _chainloaderGuids.Add(PluginGuid);

            Logger.LogInfo($"LiveModReloader ready. Scripts dir: {_scriptsDir} | Hotkey: {_reloadKey.Value}");

            if (_loadOnStartup.Value)
                ReloadScripts(null, quiet: true);
        }

        private void Update()
        {
            KeyCode key = _reloadKey.Value;
            if (key != KeyCode.None && Input.GetKeyDown(key))
            {
                ReloadScripts(null, quiet: false);
                return;
            }

            float now = Time.unscaledTime;
            if (now < _nextPollTime)
                return;
            _nextPollTime = now + 0.25f;

            // 1. Automated trigger file (BepInEx/scripts/.reload)
            if (File.Exists(_triggerFile))
            {
                List<string> filter = null;
                try
                {
                    string raw = File.ReadAllText(_triggerFile).Trim();
                    File.Delete(_triggerFile);
                    if (!string.IsNullOrEmpty(raw))
                    {
                        filter = raw
                            .Split(new[] { '\r', '\n', ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => s.Trim())
                            .Where(s => s.Length > 0)
                            .ToList();
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogWarning($"Failed reading .reload trigger: {ex.Message}");
                }

                ReloadScripts(filter, quiet: true);
                return;
            }

            // 2. Optional file-change auto-watcher
            if (_autoReloadOnChange.Value)
            {
                PollFileChanges(now);
            }
        }

        private void PollFileChanges(float now)
        {
            try
            {
                string[] dlls = Directory.GetFiles(_scriptsDir, "*.dll", SearchOption.TopDirectoryOnly);
                var currentSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < dlls.Length; i++)
                {
                    string path = dlls[i];
                    string name = Path.GetFileName(path);
                    currentSet.Add(name);
                    DateTime mtime = File.GetLastWriteTimeUtc(path);
                    if (!_lastWriteTimes.TryGetValue(name, out DateTime prev) || mtime != prev)
                    {
                        _lastWriteTimes[name] = mtime;
                        _pendingAutoFiles.Add(name);
                        _pendingAutoReloadAt = now + 0.55f;
                    }
                }

                // Unload deleted script DLLs
                var removed = _loaded.Keys.Where(k => !currentSet.Contains(k)).ToList();
                for (int i = 0; i < removed.Count; i++)
                {
                    UnloadEntry(removed[i]);
                    _lastWriteTimes.Remove(removed[i]);
                }

                if (_pendingAutoReloadAt > 0f && now >= _pendingAutoReloadAt && _pendingAutoFiles.Count > 0)
                {
                    var batch = _pendingAutoFiles.ToList();
                    _pendingAutoFiles.Clear();
                    _pendingAutoReloadAt = -1f;
                    ReloadScripts(batch, quiet: true);
                }
            }
            catch (Exception ex)
            {
                Logger.LogWarning($"Auto-watch poll error: {ex.Message}");
            }
        }

        /// <summary>
        /// Resolves a Type from the most recently hot-reloaded script assemblies first,
        /// avoiding stale types from prior reload generations in AppDomain.
        /// </summary>
        public Type FindLatestScriptType(string fullTypeName)
        {
            foreach (var entry in _loaded.Values)
            {
                if (entry.Assembly == null) continue;
                Type t = entry.Assembly.GetType(fullTypeName, false);
                if (t != null) return t;
            }
            return AccessTools.TypeByName(fullTypeName);
        }

        public void ReloadScripts(List<string> fileFilter, bool quiet)
        {
            var sw = Stopwatch.StartNew();
            _generation++;
            var errors = new List<string>();
            var reloadedPlugins = new List<string>();

            try
            {
                Directory.CreateDirectory(_scriptsDir);
                string[] allDlls = Directory.GetFiles(_scriptsDir, "*.dll", SearchOption.TopDirectoryOnly)
                    .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                HashSet<string> filterSet = null;
                if (fileFilter != null && fileFilter.Count > 0)
                {
                    filterSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string f in fileFilter)
                    {
                        string norm = f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? f : f + ".dll";
                        filterSet.Add(norm);
                    }
                }

                // Determine targets to unload & reload
                var existingFileNames = new HashSet<string>(allDlls.Select(Path.GetFileName), StringComparer.OrdinalIgnoreCase);
                var toUnload = new List<string>();
                foreach (string loadedName in _loaded.Keys)
                {
                    if (!existingFileNames.Contains(loadedName) || filterSet == null || filterSet.Contains(loadedName))
                        toUnload.Add(loadedName);
                }

                // Unload synchronously BEFORE loading new versions so OnDestroy / UnpatchSelf finish cleanly
                for (int i = 0; i < toUnload.Count; i++)
                    UnloadEntry(toUnload[i]);

                for (int i = 0; i < allDlls.Length; i++)
                {
                    string path = allDlls[i];
                    string fileName = Path.GetFileName(path);
                    _lastWriteTimes[fileName] = File.GetLastWriteTimeUtc(path);

                    if (filterSet != null && !filterSet.Contains(fileName))
                        continue;

                    LoadScriptDll(path, fileName, reloadedPlugins, errors);
                }
            }
            catch (Exception ex)
            {
                errors.Add($"Reload exception: {ex.Message}");
                Logger.LogError($"ReloadScripts failed: {ex}");
            }

            sw.Stop();
            WriteStatusFile(sw.ElapsedMilliseconds, reloadedPlugins, errors);

            string summary = $"Hot-reloaded {reloadedPlugins.Count} plugin(s) in {sw.ElapsedMilliseconds}ms"
                + (errors.Count > 0 ? $" ({errors.Count} error(s))" : "");
            Logger.LogInfo($"[Gen {_generation}] {summary}");

            if (!quiet && Player.m_localPlayer != null)
                Player.m_localPlayer.Message(MessageHud.MessageType.TopLeft, summary);
        }

        private void UnloadEntry(string fileName)
        {
            if (!_loaded.TryGetValue(fileName, out LoadedScriptEntry entry))
                return;
            _loaded.Remove(fileName);

            try
            {
                if (entry.Holder != null)
                {
                    // Synchronous destroy guarantees OnDestroy() runs immediately before next Awake()
                    DestroyImmediate(entry.Holder);
                    entry.Holder = null;
                }
            }
            catch (Exception ex)
            {
                Logger.LogWarning($"DestroyImmediate error unloading {fileName}: {ex.Message}");
            }

            // Safety net: ensure Harmony patches for every unloaded GUID are removed even if OnDestroy threw
            for (int i = 0; i < entry.Guids.Count; i++)
            {
                string guid = entry.Guids[i];
                try { Harmony.UnpatchID(guid); } catch { }
                try { Chainloader.PluginInfos.Remove(guid); } catch { }
            }

            // Remove old ManualLogSources to avoid unbounded growth across many reloads
            for (int i = 0; i < entry.LogSourceNames.Count; i++)
            {
                string srcName = entry.LogSourceNames[i];
                ILogSource match = BepInEx.Logging.Logger.Sources
                    .FirstOrDefault(s => s is ManualLogSource mls && string.Equals(mls.SourceName, srcName, StringComparison.Ordinal));
                if (match != null)
                    BepInEx.Logging.Logger.Sources.Remove(match);
            }
        }

        private void LoadScriptDll(string path, string fileName, List<string> reloadedPlugins, List<string> errors)
        {
            try
            {
                byte[] rawBytes = File.ReadAllBytes(path);
                byte[] renamedBytes;
                string newAsmName;

                using (var inMs = new MemoryStream(rawBytes))
                using (var asmDef = AssemblyDefinition.ReadAssembly(inMs))
                {
                    newAsmName = $"{asmDef.Name.Name}_hot{_generation:D3}";
                    asmDef.Name.Name = newAsmName;
                    using (var outMs = new MemoryStream())
                    {
                        asmDef.Write(outMs);
                        renamedBytes = outMs.ToArray();
                    }
                }

                Assembly asm = Assembly.Load(renamedBytes);
                Type[] types;
                try
                {
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException rtle)
                {
                    types = rtle.Types.Where(t => t != null).ToArray();
                }

                var pluginTypes = new List<Type>();
                for (int i = 0; i < types.Length; i++)
                {
                    Type t = types[i];
                    if (t != null && !t.IsAbstract && typeof(BaseUnityPlugin).IsAssignableFrom(t))
                        pluginTypes.Add(t);
                }

                if (pluginTypes.Count == 0)
                {
                    Logger.LogWarning($"No BaseUnityPlugin found in {fileName}");
                    return;
                }

                var holder = new GameObject($"LiveModReloader_{Path.GetFileNameWithoutExtension(fileName)}_g{_generation}");
                DontDestroyOnLoad(holder);

                var entry = new LoadedScriptEntry
                {
                    FileName = fileName,
                    FullPath = path,
                    Holder = holder,
                    Assembly = asm
                };

                for (int i = 0; i < pluginTypes.Count; i++)
                {
                    Type pt = pluginTypes[i];
                    BepInPlugin meta = MetadataHelper.GetMetadata(pt);
                    if (meta == null)
                        continue;

                    if (_chainloaderGuids.Contains(meta.GUID))
                    {
                        string msg = $"Skipped {fileName} ({meta.GUID}): already loaded by Chainloader in BepInEx/plugins/. Move/disable the plugins copy to hot-reload it.";
                        Logger.LogWarning(msg);
                        errors.Add(msg);
                        continue;
                    }

                    // Ensure stale Chainloader entry is absent before constructor runs
                    Chainloader.PluginInfos.Remove(meta.GUID);

                    Component comp = holder.AddComponent(pt);
                    if (comp is BaseUnityPlugin plugin)
                    {
                        if (plugin.Info != null)
                        {
                            // Point Location to the real DLL path and register in Chainloader so ConfigurationManager (F1) sees it
                            var locProp = AccessTools.Property(typeof(PluginInfo), nameof(PluginInfo.Location));
                            if (locProp != null && locProp.CanWrite)
                                locProp.SetValue(plugin.Info, path, null);
                            else
                                AccessTools.Field(typeof(PluginInfo), "<Location>k__BackingField")?.SetValue(plugin.Info, path);

                            Chainloader.PluginInfos[meta.GUID] = plugin.Info;
                        }

                        entry.Guids.Add(meta.GUID);
                        entry.LogSourceNames.Add(meta.Name);
                        string sum = $"{meta.GUID} v{meta.Version} ({newAsmName})";
                        entry.PluginSummaries.Add(sum);
                        reloadedPlugins.Add(sum);
                        Logger.LogInfo($"  Loaded {sum} from {fileName}");
                    }
                }

                if (entry.Guids.Count > 0)
                {
                    _loaded[fileName] = entry;
                }
                else
                {
                    DestroyImmediate(holder);
                }
            }
            catch (Exception ex)
            {
                string msg = $"Failed loading {fileName}: {ex.Message}";
                Logger.LogError($"{msg}\n{ex}");
                errors.Add(msg);
            }
        }

        private void WriteStatusFile(long elapsedMs, List<string> reloadedPlugins, List<string> errors)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine($"  \"generation\": {_generation},");
                sb.AppendLine($"  \"timestampUtc\": \"{DateTime.UtcNow:O}\",");
                sb.AppendLine($"  \"elapsedMs\": {elapsedMs},");
                sb.AppendLine($"  \"ok\": {(errors.Count == 0 ? "true" : "false")},");
                sb.Append("  \"loaded\": [");
                for (int i = 0; i < reloadedPlugins.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append("\"").Append(EscapeJson(reloadedPlugins[i])).Append("\"");
                }
                sb.AppendLine("],");
                sb.Append("  \"errors\": [");
                for (int i = 0; i < errors.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append("\"").Append(EscapeJson(errors[i])).Append("\"");
                }
                sb.AppendLine("]");
                sb.AppendLine("}");
                File.WriteAllText(_statusFile, sb.ToString());
            }
            catch (Exception ex)
            {
                Logger.LogWarning($"Failed writing .reload_status.json: {ex.Message}");
            }
        }

        private static string EscapeJson(string s)
        {
            return (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
        }

        private void OnDestroy()
        {
            var keys = _loaded.Keys.ToList();
            for (int i = 0; i < keys.Count; i++)
                UnloadEntry(keys[i]);
            if (Instance == this)
                Instance = null;
        }
    }
}
