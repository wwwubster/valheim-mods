using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace ConstructionQoL
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class ConstructionQoLPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.wwwubster.constructionqol";
        public const string PluginName = "Construction QoL";
        public const string PluginVersion = "1.0.0";

        // 1. Universal Snap Points
        internal static ConfigEntry<bool> UniversalSnapEnabled;
        internal static ConfigEntry<bool> AddSnapToChests;
        internal static ConfigEntry<bool> IncludePlants;
        internal static ConfigEntry<int> SkipIfSnapPointsAtLeast;

        // 2. Blueprints
        internal static ConfigEntry<bool> BlueprintsEnabled;
        internal static ConfigEntry<KeyCode> ToggleMenuKey;
        internal static ConfigEntry<float> DefaultCaptureRadius;
        internal static ConfigEntry<float> RotationStepDegrees;
        internal static ConfigEntry<bool> InstantPlaceAll;

        internal static string BlueprintDir => Path.Combine(Paths.ConfigPath, "ConstructionQoL_Blueprints");

        private Harmony _harmony;

        private void Awake()
        {
            UniversalSnapEnabled = Config.Bind("1_UniversalSnap", "Enabled", true,
                "Add native Valheim snap points to build pieces that lack them (chests, furniture, stations, etc.).");
            AddSnapToChests = Config.Bind("1_UniversalSnap", "AddSnapToChests", true,
                "Add bottom and top corner snap points to chests so they align flush and stack cleanly.");
            IncludePlants = Config.Bind("1_UniversalSnap", "IncludePlants", false,
                "Also add snap points to crops/saplings (off by default to keep farming uncluttered).");
            SkipIfSnapPointsAtLeast = Config.Bind("1_UniversalSnap", "SkipIfSnapPointsAtLeast", 4,
                "Do not add generated snap points to pieces that already have at least this many vanilla snap points.");

            BlueprintsEnabled = Config.Bind("2_Blueprints", "Enabled", true,
                "Enable saving, previewing, rotating, placing, and undoing multi-piece blueprints.");
            ToggleMenuKey = Config.Bind("2_Blueprints", "ToggleMenuKey", KeyCode.F8,
                "Hotkey to toggle the Blueprints window.");
            DefaultCaptureRadius = Config.Bind("2_Blueprints", "DefaultCaptureRadius", 12f,
                "Default radius (m) when capturing nearby player-built pieces into a blueprint.");
            RotationStepDegrees = Config.Bind("2_Blueprints", "RotationStepDegrees", 22.5f,
                "Angle step in degrees when rotating a blueprint ghost preview.");
            InstantPlaceAll = Config.Bind("2_Blueprints", "InstantPlaceAll", false,
                "If false (default), placing a blueprint spawns buildable ghosts you left-click to build/repair in one by one. If true, builds all affordable pieces instantly.");

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(UniversalSnapPatches));
            _harmony.PatchAll(typeof(BlueprintInputPatches));

            BlueprintManager.Initialize();
            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
        }

        private void Update()
        {
            BlueprintManager.Update();
        }

        private void OnGUI()
        {
            BlueprintManager.DrawGUI();
        }

        private void OnDestroy()
        {
            BlueprintManager.ClearGhost();
            _harmony?.UnpatchSelf();
        }
    }

    #region 1. Universal Snap Points
    internal static class UniversalSnapPatches
    {
        private const string SnapContainerName = "BQ_SnapPoints";
        private static readonly Dictionary<string, Vector3[]> OffsetCache = new Dictionary<string, Vector3[]>(StringComparer.Ordinal);
        private static readonly FieldInfo SnapPointsField = AccessTools.Field(typeof(Piece), "m_snapPoints");
        private static int _snapTagValid = -1;

        private static bool HasSnapTag()
        {
            if (_snapTagValid >= 0)
                return _snapTagValid == 1;
            try
            {
                var go = new GameObject();
                go.tag = "snappoint";
                UnityEngine.Object.DestroyImmediate(go);
                _snapTagValid = 1;
            }
            catch
            {
                _snapTagValid = 0;
            }
            return _snapTagValid == 1;
        }

        private static bool IsChest(Piece piece)
        {
            if (piece == null) return false;
            if (piece.GetComponent<Container>() != null) return true;
            string name = piece.gameObject.name;
            return !string.IsNullOrEmpty(name) && name.IndexOf("chest", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int CountExistingSnapPoints(Transform root)
        {
            int count = 0;
            var transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != root && transforms[i].CompareTag("snappoint"))
                    count++;
            }
            return count;
        }

        private static Vector3[] ComputeLocalSnapOffsets(Piece piece, bool isChest)
        {
            string prefabKey = Utils.GetPrefabName(piece.gameObject) + (isChest ? "|chest" : "|piece");
            if (OffsetCache.TryGetValue(prefabKey, out Vector3[] cached))
                return cached;

            bool hasBounds = false;
            Bounds localBounds = new Bounds();
            Matrix4x4 worldToLocal = piece.transform.worldToLocalMatrix;

            // Prefer colliders for crisp physical alignment; fall back to renderers if needed.
            var colliders = piece.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider col = colliders[i];
                if (col == null || col.isTrigger) continue;
                Bounds b = col.bounds;
                Vector3 c = b.center;
                Vector3 e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 lp = worldToLocal.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                    if (!hasBounds)
                    {
                        localBounds = new Bounds(lp, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        localBounds.Encapsulate(lp);
                    }
                }
            }

            if (!hasBounds)
            {
                var renderers = piece.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null || r is ParticleSystemRenderer) continue;
                    Bounds b = r.bounds;
                    Vector3 c = b.center;
                    Vector3 e = b.extents;
                    for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 lp = worldToLocal.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                        if (!hasBounds)
                        {
                            localBounds = new Bounds(lp, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            localBounds.Encapsulate(lp);
                        }
                    }
                }
            }

            if (!hasBounds || localBounds.size.sqrMagnitude < 0.0001f)
            {
                OffsetCache[prefabKey] = Array.Empty<Vector3>();
                return Array.Empty<Vector3>();
            }

            Vector3 min = localBounds.min;
            Vector3 max = localBounds.max;
            Vector3 mid = localBounds.center;

            var pts = new List<Vector3>(isChest ? 10 : 5)
            {
                // Bottom 4 corners + bottom center
                new Vector3(min.x, min.y, min.z),
                new Vector3(max.x, min.y, min.z),
                new Vector3(min.x, min.y, max.z),
                new Vector3(max.x, min.y, max.z),
                new Vector3(mid.x, min.y, mid.z),
            };

            if (isChest)
            {
                // Top 4 corners + top center so chests stack cleanly!
                pts.Add(new Vector3(min.x, max.y, min.z));
                pts.Add(new Vector3(max.x, max.y, min.z));
                pts.Add(new Vector3(min.x, max.y, max.z));
                pts.Add(new Vector3(max.x, max.y, max.z));
                pts.Add(new Vector3(mid.x, max.y, mid.z));
            }

            Vector3[] arr = pts.ToArray();
            OffsetCache[prefabKey] = arr;
            return arr;
        }

        private static void EnsureSnapPoints(Piece piece)
        {
            if (!ConstructionQoLPlugin.UniversalSnapEnabled.Value || piece == null || !HasSnapTag())
                return;
            if (piece.transform.Find(SnapContainerName) != null)
                return;

            bool isChest = IsChest(piece);
            if (isChest && !ConstructionQoLPlugin.AddSnapToChests.Value)
                return;
            if (!ConstructionQoLPlugin.IncludePlants.Value && piece.GetComponent<Plant>() != null)
                return;

            int existing = CountExistingSnapPoints(piece.transform);
            if (!isChest && existing >= ConstructionQoLPlugin.SkipIfSnapPointsAtLeast.Value)
                return;
            if (isChest && existing >= 8)
                return;

            Vector3[] offsets = ComputeLocalSnapOffsets(piece, isChest);
            if (offsets.Length == 0)
                return;

            var container = new GameObject(SnapContainerName);
            container.transform.SetParent(piece.transform, false);
            container.transform.localPosition = Vector3.zero;
            container.transform.localRotation = Quaternion.identity;

            for (int i = 0; i < offsets.Length; i++)
            {
                var pt = new GameObject($"bq_snap_{i}");
                pt.tag = "snappoint";
                pt.transform.SetParent(container.transform, false);
                pt.transform.localPosition = offsets[i];
                pt.SetActive(false);
            }

            // If Valheim cached m_snapPoints on this Piece, append our new ones too.
            if (SnapPointsField != null)
            {
                var list = SnapPointsField.GetValue(piece) as List<Transform>;
                if (list != null)
                {
                    for (int i = 0; i < container.transform.childCount; i++)
                    {
                        Transform t = container.transform.GetChild(i);
                        if (!list.Contains(t))
                            list.Add(t);
                    }
                }
            }
        }

        [HarmonyPatch(typeof(Piece), "Awake")]
        [HarmonyPostfix]
        private static void PieceAwakePostfix(Piece __instance)
        {
            EnsureSnapPoints(__instance);
        }
    }
    #endregion

    #region 2. Blueprints
    internal class BlueprintEntry
    {
        public string Prefab;
        public Vector3 LocalPos;
        public Quaternion LocalRot;
    }

    internal class BlueprintData
    {
        public string Name;
        public List<BlueprintEntry> Pieces = new List<BlueprintEntry>();
    }

    internal static class BlueprintManager
    {
        private static bool _menuOpen;
        private static string _newName = "my_blueprint";
        private static float _captureRadius = 12f;
        private static string _statusMessage = string.Empty;
        private static Vector2 _scroll;
        private static readonly List<string> _savedNames = new List<string>();
        private static Rect _windowRect = new Rect(40, 120, 320, 440);

        private static BlueprintData _activeBlueprint;
        private static GameObject _ghostRoot;
        private static float _ghostYaw;
        private static readonly List<GameObject> _placedGhosts = new List<GameObject>();
        private static readonly List<GameObject> _lastPlacedBatch = new List<GameObject>();
        private static Material _ghostMaterial;
        private static Material _ghostHoverMaterial;
        private static BlueprintGhostPiece _hoveredGhost;

        private static readonly MethodInfo TakeInputMethod = AccessTools.Method(typeof(Player), "TakeInput");
        private static bool PlayerTakeInput(Player p) => p != null && TakeInputMethod != null && (bool)TakeInputMethod.Invoke(p, null);

        private sealed class BlueprintGhostPiece : MonoBehaviour
        {
            public string Prefab;
            public Vector3 WorldPos;
            public Quaternion WorldRot;
            public Renderer[] Renderers;
        }

        public static bool IsMenuOpen => _menuOpen;
        public static bool IsPreviewing => _activeBlueprint != null && _ghostRoot != null;

        public static void Initialize()
        {
            _captureRadius = Mathf.Clamp(ConstructionQoLPlugin.DefaultCaptureRadius.Value, 3f, 40f);
            RefreshSavedList();
        }

        public static void RefreshSavedList()
        {
            _savedNames.Clear();
            try
            {
                if (!Directory.Exists(ConstructionQoLPlugin.BlueprintDir))
                    Directory.CreateDirectory(ConstructionQoLPlugin.BlueprintDir);
                foreach (string file in Directory.GetFiles(ConstructionQoLPlugin.BlueprintDir, "*.txt"))
                    _savedNames.Add(Path.GetFileNameWithoutExtension(file));
                _savedNames.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                _statusMessage = $"Dir error: {ex.Message}";
            }
        }

        private static string SanitizeName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string s = raw.Trim();
            foreach (char c in Path.GetInvalidFileNameChars())
                s = s.Replace(c, '_');
            return s;
        }

        private static Material GetGhostMaterial()
        {
            if (_ghostMaterial != null)
                return _ghostMaterial;
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            _ghostMaterial = new Material(shader);
            _ghostMaterial.color = new Color(0.25f, 0.85f, 1f, 0.45f);
            if (_ghostMaterial.HasProperty("_Mode"))
            {
                _ghostMaterial.SetFloat("_Mode", 3f);
                _ghostMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _ghostMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _ghostMaterial.SetInt("_ZWrite", 0);
                _ghostMaterial.DisableKeyword("_ALPHATEST_ON");
                _ghostMaterial.EnableKeyword("_ALPHABLEND_ON");
                _ghostMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                _ghostMaterial.renderQueue = 3000;
            }
            return _ghostMaterial;
        }

        private static Material GetGhostHoverMaterial()
        {
            if (_ghostHoverMaterial != null)
                return _ghostHoverMaterial;
            _ghostHoverMaterial = new Material(GetGhostMaterial());
            _ghostHoverMaterial.color = new Color(0.45f, 1f, 0.55f, 0.65f);
            return _ghostHoverMaterial;
        }

        private static void SetGhostHighlight(BlueprintGhostPiece ghost, bool hovered)
        {
            if (ghost == null || ghost.Renderers == null) return;
            Material mat = hovered ? GetGhostHoverMaterial() : GetGhostMaterial();
            for (int i = 0; i < ghost.Renderers.Length; i++)
            {
                if (ghost.Renderers[i] != null)
                    ghost.Renderers[i].sharedMaterial = mat;
            }
        }

        private static void UpdateGhostBuildInteraction(Player player)
        {
            if (_placedGhosts.Count == 0)
            {
                _hoveredGhost = null;
                return;
            }

            // Clean up any destroyed ghosts.
            for (int i = _placedGhosts.Count - 1; i >= 0; i--)
            {
                if (_placedGhosts[i] == null)
                    _placedGhosts.RemoveAt(i);
            }

            BlueprintGhostPiece hitGhost = null;
            Camera cam = GameCamera.instance != null ? GameCamera.instance.GetComponent<Camera>() : Camera.main;
            if (cam != null && !_menuOpen)
            {
                int mask = LayerMask.GetMask("piece_nonsolid", "Default", "piece");
                if (Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, 8f, mask, QueryTriggerInteraction.Collide))
                    hitGhost = hit.collider.GetComponentInParent<BlueprintGhostPiece>();
            }

            if (hitGhost != _hoveredGhost)
            {
                SetGhostHighlight(_hoveredGhost, false);
                _hoveredGhost = hitGhost;
                SetGhostHighlight(_hoveredGhost, true);
            }

            if (_hoveredGhost == null || !PlayerTakeInput(player))
                return;

            Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (_menuOpen && _windowRect.Contains(guiMouse))
                return;

            if (Input.GetMouseButtonDown(0))
            {
                TryBuildGhostPiece(player, _hoveredGhost);
            }
            else if (Input.GetMouseButtonDown(1) && Input.GetKey(KeyCode.LeftShift))
            {
                GameObject go = _hoveredGhost.gameObject;
                _hoveredGhost = null;
                _placedGhosts.Remove(go);
                UnityEngine.Object.Destroy(go);
                player.Message(MessageHud.MessageType.TopLeft, "Removed blueprint ghost");
            }
        }

        private static bool TryBuildGhostPiece(Player player, BlueprintGhostPiece ghost)
        {
            if (ghost == null || ZNetScene.instance == null)
                return false;

            GameObject prefab = ZNetScene.instance.GetPrefab(ghost.Prefab);
            if (prefab == null)
                return false;

            Piece pieceComp = prefab.GetComponent<Piece>();
            bool noCost = player.NoCostCheat();
            if (!noCost && pieceComp != null && !player.HaveRequirements(pieceComp, Player.RequirementMode.CanBuild))
            {
                player.Message(MessageHud.MessageType.Center, "Missing materials");
                return false;
            }

            GameObject created = UnityEngine.Object.Instantiate(prefab, ghost.WorldPos, ghost.WorldRot);
            Piece createdPiece = created.GetComponent<Piece>();
            if (createdPiece != null)
            {
                createdPiece.SetCreator(player.GetPlayerID(), Splatform.PlatformManager.DistributionPlatform.LocalUser.PlatformUserID);
                if (createdPiece.m_placeEffect != null)
                    createdPiece.m_placeEffect.Create(ghost.WorldPos, ghost.WorldRot, created.transform);
            }

            if (!noCost && pieceComp != null)
                player.ConsumeResources(pieceComp.m_resources, 0);

            _lastPlacedBatch.Add(created);
            _placedGhosts.Remove(ghost.gameObject);
            if (_hoveredGhost == ghost)
                _hoveredGhost = null;
            UnityEngine.Object.Destroy(ghost.gameObject);
            return true;
        }

        private static void ClearAllPlacedGhosts()
        {
            for (int i = 0; i < _placedGhosts.Count; i++)
            {
                if (_placedGhosts[i] != null)
                    UnityEngine.Object.Destroy(_placedGhosts[i]);
            }
            _placedGhosts.Clear();
            _hoveredGhost = null;
            _statusMessage = "Cleared all blueprint ghosts.";
        }

        public static void Update()
        {
            if (!ConstructionQoLPlugin.BlueprintsEnabled.Value)
                return;

            Player player = Player.m_localPlayer;
            if (player == null)
            {
                _menuOpen = false;
                ClearGhost();
                return;
            }

            if (Input.GetKeyDown(ConstructionQoLPlugin.ToggleMenuKey.Value) &&
                !TextInput.IsVisible() &&
                !(Chat.instance != null && Chat.instance.HasFocus()))
            {
                _menuOpen = !_menuOpen;
                if (_menuOpen)
                {
                    RefreshSavedList();
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }

            if (!IsPreviewing)
            {
                UpdateGhostBuildInteraction(player);
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                ClearGhost();
                _statusMessage = "Blueprint preview cancelled.";
                return;
            }

            float step = Mathf.Max(5f, ConstructionQoLPlugin.RotationStepDegrees.Value);
            if (Input.GetKeyDown(KeyCode.Q))
                _ghostYaw -= step;
            else if (Input.GetKeyDown(KeyCode.E))
                _ghostYaw += step;

            // Position ghost at player's aim point on ground/pieces.
            Camera cam = GameCamera.instance != null ? GameCamera.instance.GetComponent<Camera>() : Camera.main;
            if (cam != null)
            {
                int mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
                if (Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, 25f, mask, QueryTriggerInteraction.Ignore))
                    _ghostRoot.transform.position = hit.point;
                else
                    _ghostRoot.transform.position = player.transform.position + player.transform.forward * 4f;
                _ghostRoot.transform.rotation = Quaternion.Euler(0f, _ghostYaw, 0f);
            }

            // Left click outside the window places the blueprint.
            Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            bool overWindow = _menuOpen && _windowRect.Contains(guiMouse);
            if (!overWindow && Input.GetMouseButtonDown(0))
            {
                PlaceActiveBlueprint(player);
            }
        }

        public static void ClearGhost()
        {
            if (_ghostRoot != null)
                UnityEngine.Object.Destroy(_ghostRoot);
            _ghostRoot = null;
            _activeBlueprint = null;
        }

        private static bool CaptureNearPlayer(Player player, string name, float radius)
        {
            name = SanitizeName(name);
            if (string.IsNullOrEmpty(name))
            {
                _statusMessage = "Enter a blueprint name.";
                return false;
            }

            int mask = LayerMask.GetMask("piece", "piece_nonsolid", "Default", "static_solid", "Default_small");
            Collider[] cols = Physics.OverlapSphere(player.transform.position, radius, mask, QueryTriggerInteraction.Ignore);
            var seen = new HashSet<Piece>();
            var entries = new List<BlueprintEntry>();
            Vector3 anchor = player.transform.position;
            Quaternion invRot = Quaternion.Inverse(Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f));

            for (int i = 0; i < cols.Length; i++)
            {
                Piece p = cols[i].GetComponentInParent<Piece>();
                if (p == null || !seen.Add(p))
                    continue;
                if (p.GetComponent<Plant>() != null || p.GetComponent<Vagon>() != null)
                    continue;
                ZNetView nv = p.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid())
                    continue;

                string prefab = Utils.GetPrefabName(p.gameObject);
                if (string.IsNullOrEmpty(prefab) || ZNetScene.instance?.GetPrefab(prefab) == null)
                    continue;

                entries.Add(new BlueprintEntry
                {
                    Prefab = prefab,
                    LocalPos = invRot * (p.transform.position - anchor),
                    LocalRot = invRot * p.transform.rotation
                });
            }

            if (entries.Count == 0)
            {
                _statusMessage = $"No build pieces within {radius:0.#}m.";
                return false;
            }

            string path = Path.Combine(ConstructionQoLPlugin.BlueprintDir, name + ".txt");
            var inv = CultureInfo.InvariantCulture;
            using (var sw = new StreamWriter(path, false))
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    var e = entries[i];
                    sw.WriteLine(string.Format(inv, "{0}|{1:R}|{2:R}|{3:R}|{4:R}|{5:R}|{6:R}|{7:R}",
                        e.Prefab, e.LocalPos.x, e.LocalPos.y, e.LocalPos.z,
                        e.LocalRot.x, e.LocalRot.y, e.LocalRot.z, e.LocalRot.w));
                }
            }

            RefreshSavedList();
            _statusMessage = $"Saved '{name}' ({entries.Count} pieces).";
            return true;
        }

        private static BlueprintData LoadBlueprint(string name)
        {
            string path = Path.Combine(ConstructionQoLPlugin.BlueprintDir, name + ".txt");
            if (!File.Exists(path))
                return null;

            var bp = new BlueprintData { Name = name };
            var inv = CultureInfo.InvariantCulture;
            foreach (string line in File.ReadAllLines(path))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] parts = line.Split('|');
                if (parts.Length != 8) continue;
                if (!float.TryParse(parts[1], NumberStyles.Float, inv, out float px) ||
                    !float.TryParse(parts[2], NumberStyles.Float, inv, out float py) ||
                    !float.TryParse(parts[3], NumberStyles.Float, inv, out float pz) ||
                    !float.TryParse(parts[4], NumberStyles.Float, inv, out float qx) ||
                    !float.TryParse(parts[5], NumberStyles.Float, inv, out float qy) ||
                    !float.TryParse(parts[6], NumberStyles.Float, inv, out float qz) ||
                    !float.TryParse(parts[7], NumberStyles.Float, inv, out float qw))
                    continue;

                bp.Pieces.Add(new BlueprintEntry
                {
                    Prefab = parts[0],
                    LocalPos = new Vector3(px, py, pz),
                    LocalRot = new Quaternion(qx, qy, qz, qw)
                });
            }
            return bp;
        }

        private static void StartPreview(string name)
        {
            ClearGhost();
            BlueprintData bp = LoadBlueprint(name);
            if (bp == null || bp.Pieces.Count == 0 || ZNetScene.instance == null)
            {
                _statusMessage = $"Could not load '{name}'.";
                return;
            }

            _activeBlueprint = bp;
            _ghostYaw = Player.m_localPlayer != null ? Player.m_localPlayer.transform.eulerAngles.y : 0f;
            _ghostRoot = new GameObject($"BQ_Ghost_{name}");
            Material mat = GetGhostMaterial();

            for (int i = 0; i < bp.Pieces.Count; i++)
            {
                var entry = bp.Pieces[i];
                GameObject prefab = ZNetScene.instance.GetPrefab(entry.Prefab);
                if (prefab == null) continue;

                // Clone visual meshes only (no scripts/colliders/ZNetViews) for safe ghost preview.
                var mfList = prefab.GetComponentsInChildren<MeshFilter>(true);
                for (int m = 0; m < mfList.Length; m++)
                {
                    MeshFilter src = mfList[m];
                    if (src == null || src.sharedMesh == null) continue;
                    var go = new GameObject("ghost_mesh");
                    go.transform.SetParent(_ghostRoot.transform, false);
                    Vector3 relPos = prefab.transform.InverseTransformPoint(src.transform.position);
                    Quaternion relRot = Quaternion.Inverse(prefab.transform.rotation) * src.transform.rotation;
                    go.transform.localPosition = entry.LocalPos + entry.LocalRot * relPos;
                    go.transform.localRotation = entry.LocalRot * relRot;
                    go.transform.localScale = src.transform.lossyScale;

                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = src.sharedMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }

            _statusMessage = $"Previewing '{name}' ({bp.Pieces.Count} pcs). Click to place, Q/E rotate, ESC cancel.";
        }

        private static void PlaceActiveBlueprint(Player player)
        {
            if (_activeBlueprint == null || _ghostRoot == null || ZNetScene.instance == null)
                return;

            Vector3 origin = _ghostRoot.transform.position;
            Quaternion rot = _ghostRoot.transform.rotation;
            bool instant = ConstructionQoLPlugin.InstantPlaceAll.Value;

            if (!instant)
            {
                // Spawn individual buildable ghost pieces you left-click to "repair"/build in!
                Material mat = GetGhostMaterial();
                int ghostLayer = LayerMask.NameToLayer("piece_nonsolid");
                if (ghostLayer < 0) ghostLayer = 0;
                int spawned = 0;

                for (int i = 0; i < _activeBlueprint.Pieces.Count; i++)
                {
                    var entry = _activeBlueprint.Pieces[i];
                    GameObject prefab = ZNetScene.instance.GetPrefab(entry.Prefab);
                    if (prefab == null) continue;

                    Vector3 worldPos = origin + rot * entry.LocalPos;
                    Quaternion worldRot = rot * entry.LocalRot;

                    var ghostGo = new GameObject($"BQ_GhostPiece_{entry.Prefab}");
                    ghostGo.layer = ghostLayer;
                    ghostGo.transform.SetPositionAndRotation(worldPos, worldRot);

                    var mfList = prefab.GetComponentsInChildren<MeshFilter>(true);
                    var renderers = new List<Renderer>(mfList.Length);
                    bool hasBounds = false;
                    Bounds combined = new Bounds();

                    for (int m = 0; m < mfList.Length; m++)
                    {
                        MeshFilter src = mfList[m];
                        if (src == null || src.sharedMesh == null) continue;
                        var meshGo = new GameObject("mesh");
                        meshGo.layer = ghostLayer;
                        meshGo.transform.SetParent(ghostGo.transform, false);
                        Vector3 relPos = prefab.transform.InverseTransformPoint(src.transform.position);
                        Quaternion relRot = Quaternion.Inverse(prefab.transform.rotation) * src.transform.rotation;
                        meshGo.transform.localPosition = relPos;
                        meshGo.transform.localRotation = relRot;
                        meshGo.transform.localScale = src.transform.lossyScale;

                        var mf = meshGo.AddComponent<MeshFilter>();
                        mf.sharedMesh = src.sharedMesh;
                        var mr = meshGo.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = mat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        renderers.Add(mr);

                        if (!hasBounds)
                        {
                            combined = mr.bounds;
                            hasBounds = true;
                        }
                        else
                        {
                            combined.Encapsulate(mr.bounds);
                        }
                    }

                    // Add a lightweight trigger BoxCollider so left-clicking hits this ghost cleanly.
                    var box = ghostGo.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    if (hasBounds)
                    {
                        box.center = ghostGo.transform.InverseTransformPoint(combined.center);
                        box.size = combined.size;
                    }
                    else
                    {
                        box.size = Vector3.one;
                    }

                    var comp = ghostGo.AddComponent<BlueprintGhostPiece>();
                    comp.Prefab = entry.Prefab;
                    comp.WorldPos = worldPos;
                    comp.WorldRot = worldRot;
                    comp.Renderers = renderers.ToArray();

                    _placedGhosts.Add(ghostGo);
                    spawned++;
                }

                string gMsg = $"Placed {spawned} ghost piece(s). Left-click each to build it in!";
                _statusMessage = gMsg;
                player.Message(MessageHud.MessageType.Center, gMsg);
                ClearGhost();
                return;
            }

            bool noCost = player.NoCostCheat();
            int placed = 0;
            int skipped = 0;

            _lastPlacedBatch.Clear();
            for (int i = 0; i < _activeBlueprint.Pieces.Count; i++)
            {
                var entry = _activeBlueprint.Pieces[i];
                GameObject prefab = ZNetScene.instance.GetPrefab(entry.Prefab);
                if (prefab == null)
                {
                    skipped++;
                    continue;
                }

                Piece pieceComp = prefab.GetComponent<Piece>();
                if (!noCost && pieceComp != null && !player.HaveRequirements(pieceComp, Player.RequirementMode.CanBuild))
                {
                    skipped++;
                    continue;
                }

                Vector3 worldPos = origin + rot * entry.LocalPos;
                Quaternion worldRot = rot * entry.LocalRot;
                GameObject created = UnityEngine.Object.Instantiate(prefab, worldPos, worldRot);
                Piece createdPiece = created.GetComponent<Piece>();
                if (createdPiece != null)
                    createdPiece.SetCreator(player.GetPlayerID(), Splatform.PlatformManager.DistributionPlatform.LocalUser.PlatformUserID);

                if (!noCost && pieceComp != null)
                    player.ConsumeResources(pieceComp.m_resources, 0);

                _lastPlacedBatch.Add(created);
                placed++;
            }

            string msg = skipped > 0
                ? $"Placed {placed} piece(s) ({skipped} skipped — missing materials)."
                : $"Placed {placed} piece(s)!";
            _statusMessage = msg;
            player.Message(MessageHud.MessageType.Center, msg);
            ClearGhost();
        }

        private static void UndoLastBatch(Player player)
        {
            int removed = 0;
            for (int i = 0; i < _lastPlacedBatch.Count; i++)
            {
                GameObject go = _lastPlacedBatch[i];
                if (go == null) continue;
                ZNetView nv = go.GetComponent<ZNetView>();
                if (nv != null && nv.IsValid())
                {
                    if (!nv.IsOwner()) nv.ClaimOwnership();
                    ZNetScene.instance?.Destroy(go);
                }
                else
                {
                    UnityEngine.Object.Destroy(go);
                }
                removed++;
            }
            _lastPlacedBatch.Clear();
            _statusMessage = removed > 0 ? $"Undid {removed} piece(s)." : "Nothing to undo.";
            player?.Message(MessageHud.MessageType.Center, _statusMessage);
        }

        public static void DrawGUI()
        {
            if (!_menuOpen || !ConstructionQoLPlugin.BlueprintsEnabled.Value)
                return;

            _windowRect = GUILayout.Window(948271, _windowRect, DrawWindowContents, "Construction QoL — Blueprints (F8)");
        }

        private static void DrawWindowContents(int id)
        {
            GUILayout.Label($"Save near me (radius: {_captureRadius:0}m)");
            _captureRadius = GUILayout.HorizontalSlider(_captureRadius, 3f, 40f);
            GUILayout.BeginHorizontal();
            _newName = GUILayout.TextField(_newName, 40, GUILayout.ExpandWidth(true));
            if (GUILayout.Button("Save", GUILayout.Width(60)) && Player.m_localPlayer != null)
                CaptureNearPlayer(Player.m_localPlayer, _newName, _captureRadius);
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label($"Saved Blueprints ({_savedNames.Count}):");
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(180));
            for (int i = 0; i < _savedNames.Count; i++)
            {
                string bpName = _savedNames[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(bpName, GUILayout.ExpandWidth(true));
                if (GUILayout.Button("Preview", GUILayout.Width(65)))
                    StartPreview(bpName);
                if (GUILayout.Button("X", GUILayout.Width(24)))
                {
                    string path = Path.Combine(ConstructionQoLPlugin.BlueprintDir, bpName + ".txt");
                    if (File.Exists(path)) File.Delete(path);
                    RefreshSavedList();
                    _statusMessage = $"Deleted '{bpName}'.";
                    break;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            GUILayout.Space(6);
            if (IsPreviewing)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Rot -")) _ghostYaw -= ConstructionQoLPlugin.RotationStepDegrees.Value;
                if (GUILayout.Button("Rot +")) _ghostYaw += ConstructionQoLPlugin.RotationStepDegrees.Value;
                if (GUILayout.Button("Place") && Player.m_localPlayer != null) PlaceActiveBlueprint(Player.m_localPlayer);
                if (GUILayout.Button("Cancel")) ClearGhost();
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button($"Undo ({_lastPlacedBatch.Count})") && Player.m_localPlayer != null)
                UndoLastBatch(Player.m_localPlayer);
            if (_placedGhosts.Count > 0 && GUILayout.Button($"Clear Ghosts ({_placedGhosts.Count})"))
                ClearAllPlacedGhosts();
            if (GUILayout.Button("Close", GUILayout.Width(55)))
                _menuOpen = false;
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_statusMessage))
                GUILayout.Label(_statusMessage);

            GUI.DragWindow();
        }
    }

    [HarmonyPatch(typeof(Player), "TakeInput")]
    internal static class BlueprintInputPatches
    {
        private static void Postfix(ref bool __result)
        {
            if (BlueprintManager.IsMenuOpen)
                __result = false;
        }
    }
    #endregion
}
