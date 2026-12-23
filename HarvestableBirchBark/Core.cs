[assembly: MelonInfo(typeof(HarvestableBirchBark.Core), "Harvestable Birch Bark", "1.0.0", "EtherSystem", null)]
[assembly: MelonGame("Hinterland", "TheLongDark")]
[assembly: MelonAdditionalDependencies("ModSettings", "ModData")]

namespace HarvestableBirchBark
{
    public class Core : MelonMod
    {
        public override void OnInitializeMelon()
        {
            Settings.OnLoad();
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            ClearBirchTrees();
            ResetHarvest();

            if (sceneName.StartsWith("MainMenu")) UnloadHarvestedTrees();
        }

        public override void OnUpdate()
        {
            UpdateHarvest();
        }

        // --------------------------------------------------
        // HARVEST
        // --------------------------------------------------

        private const string BarkGearName = "GEAR_BarkTinder";
        private const float HarvestRange = 2f;
        private const float ProgressBarSeconds = 5f;

        private static readonly string[] s_KnifeNames =
        [
            "GEAR_CougarClawKnife",
            "GEAR_Knife",
            "GEAR_KnifeImprovised",
            "GEAR_SurvivalKnife",
            "GEAR_JeremiahKnife",
            "GEAR_KnifeScrapMetal"
        ];

        private static BirchTree? s_Target;
        private static GearItem? s_BarkPrefab;
        private static bool s_InProgress;
        private static Action<bool, bool, float>? s_ProgressCallback;

        private static void ResetHarvest()
        {
            s_Target = null;
            s_InProgress = false;
        }

        private static void UpdateHarvest()
        {
            s_Target = CanInteract() ? FindTarget() : null;

            if (s_Target != null && IsKeyPressed()) StartHarvest(s_Target);
        }

        private static bool TryConsumeFireAction(MonoBehaviour context)
        {
            if (!InputManager.GetFirePressed(context)) return false;
            if (s_InProgress) return true;
            if (s_Target == null || !IsKeyPressed() || !CanInteract()) return false;

            StartHarvest(s_Target);

            return true;
        }

        private static void ShowPrompt(Panel_HUD hud)
        {
            if (s_Target == null || s_Target.Object == null || hud == null) return;
            if (hud.GetHideHudElements() || hud.IsItemProgressBarActive()) return;
            if (hud.m_HoverTextObject != null && !hud.m_HoverTextObject.activeSelf) hud.m_HoverTextObject.SetActive(true);

            hud.SetHoverText("Birch Tree\nHarvest", s_Target.Object, HoverTextState.CanInteract);
        }

        private static bool CanInteract()
        {
            if (s_InProgress || Settings.options == null) return false;
            if (!IsScenePlayable() || GameManager.m_IsPaused) return false;
            if (GameManager.ControlsLocked() || InterfaceManager.IsOverlayActiveImmediate()) return false;

            PlayerManager playerManager = GameManager.GetPlayerManagerComponent();

            return playerManager != null && !playerManager.IsInPlacementMode() && !WouldBlockWeapon(playerManager);
        }

        private static bool IsScenePlayable()
        {
            string scene = GameManager.m_ActiveScene;

            return !string.IsNullOrEmpty(scene) && !scene.StartsWith("MainMenu") && scene != "Boot" && scene != "Empty";
        }

        private static bool WouldBlockWeapon(PlayerManager playerManager)
        {
            if (Settings.options.InteractionKey != KeyCode.Mouse0) return false;

            GearItem item = playerManager.m_ItemInHands;

            return item != null && (item.m_GunItem != null || item.m_BowItem != null);
        }

        private static BirchTree? FindTarget()
        {
            BirchTree? tree = FindTreeUnderCrosshair(HarvestRange);
            if (tree == null || IsHarvested(tree.Trunk)) return null;

            GameObject other = GameManager.GetPlayerManagerComponent().GetInteractiveObjectUnderCrosshairs(HarvestRange);

            return other == null || other.transform.IsChildOf(tree.Object.transform) ? tree : null;
        }

        private static bool IsKeyPressed()
        {
            return InputManager.GetKeyDown(InputManager.m_CurrentContext, Settings.options.InteractionKey);
        }

        private static void StartHarvest(BirchTree tree)
        {
            if (!HasKnife())
            {
                GameAudioManager.PlayGUIError();
                HUDMessage.AddMessage("Requires a knife to harvest birch bark", false, false);
                return;
            }

            Panel_GenericProgressBar progressBar = InterfaceManager.GetPanel<Panel_GenericProgressBar>();
            if (progressBar == null) return;

            s_Target = null;
            s_InProgress = true;
            GameManager.GetPlayerVoiceComponent()?.BlockNonCriticalVoiceForDuration(10f);

            s_ProgressCallback = new Action<bool, bool, float>((success, cancelled, progress) => EndHarvest(tree, success && !cancelled));
            progressBar.Launch("Harvesting birch bark...", ProgressBarSeconds, Settings.options.HarvestMinutes, 0f, (string?)null, (string?)null, false, true, s_ProgressCallback);
        }

        private static void EndHarvest(BirchTree tree, bool completed)
        {
            s_InProgress = false;

            if (!completed || IsHarvested(tree.Trunk)) return;

            GearItem? bark = GetBarkPrefab();
            if (bark == null) return;

            MarkHarvested(tree.Trunk);

            int amount = UnityEngine.Random.Range(0f, 100f) < Settings.options.ExtraBirchBarkChance ? 2 : 1;

            for (int i = 0; i < amount; i++) GameManager.GetPlayerManagerComponent().InstantiateItemInPlayerInventory(bark, 1);
        }

        private static bool HasKnife()
        {
            Inventory inventory = GameManager.GetInventoryComponent();
            if (inventory == null) return false;

            for (int i = 0; i < s_KnifeNames.Length; i++)
            {
                if (inventory.GetNonRuinedItem(s_KnifeNames[i]) != null) return true;
            }

            return false;
        }

        private static GearItem? GetBarkPrefab()
        {
            if (s_BarkPrefab != null) return s_BarkPrefab;

            GameObject prefab = Addressables.LoadAssetAsync<GameObject>(BarkGearName).WaitForCompletion();
            if (prefab != null) s_BarkPrefab = prefab.GetComponent<GearItem>();

            return s_BarkPrefab;
        }

        // --------------------------------------------------
        // BIRCH TREE DETECTION
        // --------------------------------------------------

        private sealed class BirchTree
        {
            internal readonly GameObject Object;
            internal readonly Vector3 Trunk;

            internal BirchTree(GameObject gameObject, Vector3 trunk)
            {
                Object = gameObject;
                Trunk = trunk;
            }
        }

        private const float TrunkRadius = 0.35f;
        private const float TrunkHeight = 3f;
        private const float MaxPivotOffset = 2f;
        private const int MaxParents = 8;

        private static readonly string[] s_NameHints = ["TRN_BirchTree_", "TRN_TreeBirchBark_"];
        private static readonly List<BirchTree> s_BirchTrees = [];

        private static bool s_BirchTreesScanned;
        private static int s_LastColliderId;
        private static BirchTree? s_LastColliderTree;

        private static void ClearBirchTrees()
        {
            s_BirchTrees.Clear();
            s_BirchTreesScanned = false;
            s_LastColliderId = 0;
            s_LastColliderTree = null;
        }

        private static BirchTree? FindTreeUnderCrosshair(float range)
        {
            Camera camera = GameManager.GetMainCamera();
            if (camera == null) return null;

            Transform view = camera.transform;
            Vector3 origin = view.position;
            Vector3 direction = view.forward;
            float reach = range;

            if (Physics.Raycast(new Ray(origin, direction), out RaycastHit hit, range, ~0, QueryTriggerInteraction.Ignore) && hit.collider != null)
            {
                BirchTree? tree = GetTreeFromCollider(hit.collider);
                if (tree != null) return tree;

                reach = hit.distance;
            }

            return GetTreeFromTrunks(origin, direction, reach + TrunkRadius);
        }

        private static float HorizontalSqrDistance(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x;
            float z = a.z - b.z;

            return x * x + z * z;
        }

        private static BirchTree? GetTreeFromCollider(Collider collider)
        {
            int id = collider.GetInstanceID();
            if (id == s_LastColliderId) return s_LastColliderTree;

            GameObject? root = FindTreeRoot(collider.gameObject);

            s_LastColliderId = id;
            s_LastColliderTree = root != null ? new BirchTree(root, GetTrunkPosition(root)) : null;

            return s_LastColliderTree;
        }

        private static BirchTree? GetTreeFromTrunks(Vector3 origin, Vector3 direction, float reach)
        {
            if (!s_BirchTreesScanned) ScanBirchTrees();

            float flatSqrLength = direction.x * direction.x + direction.z * direction.z;
            if (flatSqrLength < 0.01f) return null;

            BirchTree? best = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < s_BirchTrees.Count; i++)
            {
                Vector3 trunk = s_BirchTrees[i].Trunk;
                float distance = ((trunk.x - origin.x) * direction.x + (trunk.z - origin.z) * direction.z) / flatSqrLength;

                if (distance < 0f || distance > reach || distance >= bestDistance) continue;

                Vector3 point = origin + direction * distance;

                if (HorizontalSqrDistance(point, trunk) > TrunkRadius * TrunkRadius) continue;
                if (point.y < trunk.y - TrunkRadius || point.y > trunk.y + TrunkHeight) continue;

                best = s_BirchTrees[i];
                bestDistance = distance;
            }

            return best != null && best.Object != null ? best : null;
        }

        private static void ScanBirchTrees()
        {
            s_BirchTreesScanned = true;

            foreach (Renderer renderer in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if (renderer == null || !LooksLikeBirch(renderer)) continue;

                GameObject? root = FindTreeRoot(renderer.gameObject);
                if (root == null) continue;

                Vector3 trunk = GetTrunkPosition(root);
                if (!IsKnownTree(trunk)) s_BirchTrees.Add(new BirchTree(root, trunk));
            }
        }

        private static bool IsKnownTree(Vector3 trunk)
        {
            for (int i = 0; i < s_BirchTrees.Count; i++)
            {
                if (IsSameTree(s_BirchTrees[i].Trunk, trunk)) return true;
            }

            return false;
        }

        private static bool LooksLikeBirch(Renderer renderer)
        {
            if (HasBirchName(renderer.name)) return true;

            Transform parent = renderer.transform.parent;
            if (parent != null && HasBirchName(parent.name)) return true;

            return HasBirchMaterial(renderer);
        }

        private static GameObject? FindTreeRoot(GameObject start)
        {
            GameObject? root = null;
            Transform current = start.transform;
            Vector3 startPosition = current.position;

            for (int i = 0; current != null && i < MaxParents; i++)
            {
                if (HasBirchName(current.name) && HorizontalSqrDistance(current.position, startPosition) <= MaxPivotOffset * MaxPivotOffset) root = current.gameObject;

                current = current.parent;
            }

            if (root != null) return root;

            return HasBirchMaterial(start.GetComponentInChildren<Renderer>()) ? start : null;
        }

        private static Vector3 GetTrunkPosition(GameObject root)
        {
            Vector3 position = root.transform.position;
            Renderer renderer = root.GetComponentInChildren<Renderer>();
            if (renderer == null) return position;

            Bounds bounds = renderer.bounds;
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            bool pivotInside = position.x >= min.x && position.x <= max.x && position.z >= min.z && position.z <= max.z;

            return pivotInside ? position : new Vector3(bounds.center.x, min.y, bounds.center.z);
        }

        private static bool HasBirchMaterial(Renderer renderer)
        {
            if (renderer == null) return false;

            Material material = renderer.sharedMaterial;
            if (material == null) return false;
            if (HasBirchName(material.name)) return true;
            if (!material.HasProperty("_MainTex")) return false;

            Texture texture = material.mainTexture;

            return texture != null && HasBirchName(texture.name);
        }

        private static bool HasBirchName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;

            for (int i = 0; i < s_NameHints.Length; i++)
            {
                if (name.Contains(s_NameHints[i], StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }

        // --------------------------------------------------
        // HARVESTED TREES
        // --------------------------------------------------

        private const float SameTreeDistance = 0.4f;

        private static readonly ModDataManager s_DataManager = new("HarvestableBirchBark", false);

        private static Dictionary<string, List<float[]>> s_HarvestedTrees = [];
        private static bool s_HarvestedTreesLoaded;

        private static bool IsSameTree(Vector3 a, Vector3 b)
        {
            return HorizontalSqrDistance(a, b) <= SameTreeDistance * SameTreeDistance;
        }

        private static bool IsHarvested(Vector3 trunk)
        {
            LoadHarvestedTrees();

            if (!s_HarvestedTrees.TryGetValue(GameManager.m_ActiveScene, out List<float[]>? trees)) return false;

            for (int i = 0; i < trees.Count; i++)
            {
                if (!IsSameTree(new Vector3(trees[i][0], 0f, trees[i][1]), trunk)) continue;
                if (GetHoursPlayed() - trees[i][2] < Settings.options.RespawnDays * 24f) return true;

                trees.RemoveAt(i);
                return false;
            }

            return false;
        }

        private static void MarkHarvested(Vector3 trunk)
        {
            if (IsHarvested(trunk)) return;

            string scene = GameManager.m_ActiveScene;

            if (!s_HarvestedTrees.TryGetValue(scene, out List<float[]>? trees))
            {
                trees = [];
                s_HarvestedTrees[scene] = trees;
            }

            trees.Add([MathF.Round(trunk.x, 2), MathF.Round(trunk.z, 2), GetHoursPlayed()]);
        }

        private static void SaveHarvestedTrees()
        {
            if (s_HarvestedTreesLoaded) s_DataManager.Save(JsonSerializer.Serialize(s_HarvestedTrees));
        }

        private static void UnloadHarvestedTrees()
        {
            s_HarvestedTrees.Clear();
            s_HarvestedTreesLoaded = false;
        }

        private static float GetHoursPlayed()
        {
            return GameManager.GetTimeOfDayComponent().GetHoursPlayedNotPaused();
        }

        private static void LoadHarvestedTrees()
        {
            if (s_HarvestedTreesLoaded) return;

            s_HarvestedTreesLoaded = true;
            s_HarvestedTrees.Clear();

            string? data = s_DataManager.Load();
            if (string.IsNullOrEmpty(data)) return;

            try
            {
                s_HarvestedTrees = JsonSerializer.Deserialize<Dictionary<string, List<float[]>>>(data) ?? [];

                foreach (List<float[]> trees in s_HarvestedTrees.Values) trees.RemoveAll(tree => tree.Length != 3);
            }
            catch (JsonException exception)
            {
                MelonLogger.Error($"Could not read the harvested birch trees of this save: {exception.Message}");
            }
        }

        // --------------------------------------------------
        // PATCHES
        // --------------------------------------------------

        [HarmonyPatch(typeof(InputManager), nameof(InputManager.ProcessFireAction))]
        private static class InputManager_ProcessFireAction
        {
            private static bool Prefix(MonoBehaviour context)
            {
                return !TryConsumeFireAction(context);
            }
        }

        [HarmonyPatch(typeof(PlayerManager), nameof(PlayerManager.UpdateHUDText))]
        private static class PlayerManager_UpdateHUDText
        {
            private static void Postfix(Panel_HUD hud)
            {
                ShowPrompt(hud);
            }
        }

        [HarmonyPatch(typeof(SaveGameSystem), nameof(SaveGameSystem.SaveGlobalData))]
        private static class SaveGameSystem_SaveGlobalData
        {
            private static void Postfix()
            {
                SaveHarvestedTrees();
            }
        }
    }
}