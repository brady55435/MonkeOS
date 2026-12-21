using ExitGames.Client.Photon;
using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using GorillaComputer.Tools;
using GorillaLibrary.Extensions;
using GorillaLibrary.Models;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GorillaComputer.Screens
{
    internal class CosmeticsScreen : ComputerScreen
    {
        public override string Title => "Cosmetics";
        public override string Summary => _inPresetsMode
            ? "[1-5] Load Preset | [ENTER] Save | [DEL] Clear\n[OPT 3] Back to Cosmetics"
            : "[1/2] Select | [3] Hand | [ENTER] Equip\n[OPT 1] Unequip All | [OPT 2] Refresh | [OPT 3] Outfits";

        public static CosmeticsScreen Instance { get; private set; }
        public static event Action OnCosmeticsChanged;

        public enum CosmeticSlot { Hat, Badge, Holdable, Material, Shirt }
        private enum HandMode { Both, Right, Left }
        private HandMode _holdableHand = HandMode.Both;

        public class CosmeticItem
        {
            public string FilePath;
            public string Name;
            public CosmeticSlot Slot;
        }

        private readonly List<CosmeticItem> _items = [];
        private int _selectedIndex = 0;

        private bool _inPresetsMode = false;
        private int _selectedPreset = 0;
        private const int PresetCount = 5;

        private NetChannel _cosmeticsChannel;
        private readonly Dictionary<string, Hashtable> _remoteChannelProps = [];
        private readonly HashSet<string> _knownRemoteUserIds = [];

        private readonly Dictionary<CosmeticSlot, List<GameObject>> _equippedObjects = [];
        private readonly Dictionary<CosmeticSlot, AssetBundle> _equippedBundles = [];
        private readonly Dictionary<CosmeticSlot, string> _equippedNames = [];
        private Material _originalSkinMaterial;

        private readonly Dictionary<VRRig, Dictionary<CosmeticSlot, List<GameObject>>> _remoteObjects = [];
        private readonly Dictionary<VRRig, Dictionary<CosmeticSlot, string>> _remoteNames = [];
        private readonly Dictionary<string, AssetBundle> _sharedBundles = [];
        private float _nextNetSyncTime;
        private bool _wasInRoom;
        private bool _restoredSavedCosmetics;

        private string _statusMessage = "Drop .hat/.badge/.holdable/.material/.gshirt in CustomCosmetics/ or Shirts/";

        private static string CosmeticsFolder => Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "CustomCosmetics");
        private static string ShirtsFolder => Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "Shirts");

        private static readonly (string ChildName, GorillaRigBone Bone)[] ShirtBoneMap =
        [
            ("Body", GorillaRigBone.Body),
            ("BodyObject", GorillaRigBone.Body),
            ("Head", GorillaRigBone.Head),
            ("HeadObject", GorillaRigBone.Head),
            ("LeftUpper", GorillaRigBone.LeftUpperArm),
            ("LeftUpperArm", GorillaRigBone.LeftUpperArm),
            ("LUpperArm", GorillaRigBone.LeftUpperArm),
            ("RightUpper", GorillaRigBone.RightUpperArm),
            ("RightUpperArm", GorillaRigBone.RightUpperArm),
            ("RUpperArm", GorillaRigBone.RightUpperArm),
            ("LeftLower", GorillaRigBone.LeftLowerArm),
            ("LeftLowerArm", GorillaRigBone.LeftLowerArm),
            ("LLowerArm", GorillaRigBone.LeftLowerArm),
            ("RightLower", GorillaRigBone.RightLowerArm),
            ("RightLowerArm", GorillaRigBone.RightLowerArm),
            ("RLowerArm", GorillaRigBone.RightLowerArm),
            ("LeftHand", GorillaRigBone.LeftHand),
            ("LHand", GorillaRigBone.LeftHand),
            ("RightHand", GorillaRigBone.RightHand),
            ("RHand", GorillaRigBone.RightHand)
        ];

        public void Awake()
        {
            Instance = this;
            _holdableHand = (HandMode)Mathf.Clamp(PlayerPrefs.GetInt("MonkeOS_HoldableHand", 0), 0, 2);
            RefreshList();

            try
            {
                _cosmeticsChannel = new NetChannel("MonkeOS.CustomCosmetics");
                _cosmeticsChannel.OnReceivedMessage += OnNetChannelMessage;
            }
            catch (Exception ex)
            {
                Logging.Warning($"[Cosmetics] NetChannel init skipped: {ex.Message}");
            }
        }

        private void OnDestroy()
        {
            try
            {
                if (_cosmeticsChannel != null)
                {
                    _cosmeticsChannel.OnReceivedMessage -= OnNetChannelMessage;
                    _cosmeticsChannel.Dispose();
                    _cosmeticsChannel = null;
                }
            }
            catch { }
        }

        public void TickBackground()
        {
            if (!_restoredSavedCosmetics && GorillaTagger.Instance?.offlineVRRig != null)
            {
                _restoredSavedCosmetics = true;
                RestoreEquippedState();
            }

            bool inRoom = PhotonNetwork.InRoom;
            if (inRoom && !_wasInRoom)
            {
                BroadcastNetworkedCosmetics();
            }
            else if (!inRoom && _wasInRoom)
            {
                _remoteChannelProps.Clear();
                _knownRemoteUserIds.Clear();
            }
            _wasInRoom = inRoom;

            if (Time.realtimeSinceStartup > _nextNetSyncTime)
            {
                _nextNetSyncTime = Time.realtimeSinceStartup + 2f;
                SyncRemotePlayers();
            }
        }

        public List<CosmeticItem> GetItemsForSlot(CosmeticSlot slot)
        {
            if (_items.Count == 0) RefreshList();
            return _items.Where(i => i.Slot == slot).ToList();
        }

        public bool IsItemEquipped(CosmeticItem item)
        {
            return item != null && _equippedNames.TryGetValue(item.Slot, out string current) &&
                   string.Equals(current, item.Name, StringComparison.OrdinalIgnoreCase);
        }

        public CosmeticItem GetEquippedItem(CosmeticSlot slot)
        {
            if (!_equippedNames.TryGetValue(slot, out string name) || string.IsNullOrEmpty(name))
                return null;
            return _items.FirstOrDefault(i => i.Slot == slot && string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        public void ToggleEquipItem(CosmeticItem item)
        {
            if (item == null) return;
            if (IsItemEquipped(item))
            {
                UnequipSlot(item.Slot);
                _statusMessage = $"Unequipped {item.Name}";
            }
            else
            {
                EquipItem(item);
            }

            BroadcastNetworkedCosmetics();
            SaveEquippedState();
            OnCosmeticsChanged?.Invoke();
            UpdateScreen();
        }

        private void SaveEquippedState()
        {
            PlayerPrefs.SetInt("MonkeOS_HoldableHand", (int)_holdableHand);
            foreach (CosmeticSlot slot in Enum.GetValues(typeof(CosmeticSlot)))
            {
                string eq = _equippedNames.TryGetValue(slot, out var n) ? n : "";
                PlayerPrefs.SetString($"MonkeOS_Equipped_{slot}", eq);
            }
            PlayerPrefs.Save();
        }

        private void RestoreEquippedState()
        {
            bool restoredAny = false;
            foreach (CosmeticSlot slot in Enum.GetValues(typeof(CosmeticSlot)))
            {
                string saved = PlayerPrefs.GetString($"MonkeOS_Equipped_{slot}", "");
                if (string.IsNullOrEmpty(saved)) continue;
                var item = _items.FirstOrDefault(i => i.Slot == slot && string.Equals(i.Name, saved, StringComparison.OrdinalIgnoreCase));
                if (item != null)
                {
                    EquipItem(item);
                    restoredAny = true;
                }
            }
            if (restoredAny)
            {
                BroadcastNetworkedCosmetics();
                OnCosmeticsChanged?.Invoke();
            }
        }

        private AssetBundle GetOrLoadBundle(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;
            if (_sharedBundles.TryGetValue(filePath, out var bundle) && bundle != null) return bundle;

            try
            {
                byte[] header = new byte[4];
                using (var fs = File.OpenRead(filePath))
                {
                    fs.Read(header, 0, 4);
                }

                bool isZip = header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04;
                if (isZip)
                {
                    using var zip = ZipFile.OpenRead(filePath);
                    var bundleEntry = zip.Entries
                        .Where(e => e.Length > 0 &&
                                    !e.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
                                    !e.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) &&
                                    !e.FullName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) &&
                                    !e.FullName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(e => e.Length)
                        .FirstOrDefault();

                    if (bundleEntry != null)
                    {
                        using var ms = new MemoryStream();
                        using var s = bundleEntry.Open();
                        s.CopyTo(ms);
                        bundle = AssetBundle.LoadFromMemory(ms.ToArray());
                    }
                }
                else
                {
                    bundle = AssetBundle.LoadFromFile(filePath);
                }

                if (bundle != null) _sharedBundles[filePath] = bundle;
                return bundle;
            }
            catch (Exception ex)
            {
                Logging.Warning($"[CosmeticsScreen] Failed loading bundle '{filePath}': {ex.Message}");
                return null;
            }
        }

        public GameObject GetPreviewAsset(CosmeticItem item)
        {
            if (item == null) return null;
            var bundle = GetOrLoadBundle(item.FilePath);
            if (bundle == null) return null;

            GameObject asset = bundle.LoadAllAssets<GameObject>().FirstOrDefault();
            if (asset == null) return null;

            if (item.Slot == CosmeticSlot.Holdable)
            {
                var hd = asset.GetComponent<HoldableDescriptor>();
                if (hd != null) return hd.rightHandObject ?? hd.leftHandObject ?? asset;
            }
            return asset;
        }

        public void RefreshList()
        {
            _items.Clear();
            Directory.CreateDirectory(CosmeticsFolder);
            Directory.CreateDirectory(ShirtsFolder);

            string[] exts = [".hat", ".badge", ".holdable", ".material", ".cmat", ".gshirt", ".shirt"];
            var files = Directory.GetFiles(CosmeticsFolder, "*.*", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(ShirtsFolder, "*.*", SearchOption.AllDirectories))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(f => exts.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .OrderBy(Path.GetFileName);

            foreach (var file in files)
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                CosmeticSlot slot = ext switch
                {
                    ".hat" => CosmeticSlot.Hat,
                    ".badge" => CosmeticSlot.Badge,
                    ".holdable" => CosmeticSlot.Holdable,
                    ".gshirt" or ".shirt" => CosmeticSlot.Shirt,
                    _ => CosmeticSlot.Material
                };

                _items.Add(new CosmeticItem
                {
                    FilePath = file,
                    Name = Path.GetFileNameWithoutExtension(file),
                    Slot = slot
                });
            }

            if (_selectedIndex >= _items.Count) _selectedIndex = 0;
            OnCosmeticsChanged?.Invoke();
        }

        private Hashtable BuildCosmeticsPayload()
        {
            string hat = _equippedNames.TryGetValue(CosmeticSlot.Hat, out var h) ? h : "";
            string badge = _equippedNames.TryGetValue(CosmeticSlot.Badge, out var b) ? b : "";
            string hold = _equippedNames.TryGetValue(CosmeticSlot.Holdable, out var hd) ? hd : "";
            string mat = _equippedNames.TryGetValue(CosmeticSlot.Material, out var m) ? m : "";
            string shirt = _equippedNames.TryGetValue(CosmeticSlot.Shirt, out var sh) ? sh : "";

            string rHold = (_holdableHand == HandMode.Both || _holdableHand == HandMode.Right) ? hold : "";
            string lHold = (_holdableHand == HandMode.Both || _holdableHand == HandMode.Left) ? hold : "";

            return new Hashtable
            {
                ["Hat"] = hat,
                ["Badge"] = badge,
                ["Holdable"] = hold,
                ["Material"] = mat,
                ["Shirt"] = shirt,
                ["CustomHat"] = hat,
                ["CustomBadge"] = badge,
                ["CustomRHoldable"] = rHold,
                ["CustomLHoldable"] = lHold,
                ["CustomMaterial"] = mat,
                ["CustomShirt"] = shirt
            };
        }

        private void BroadcastNetworkedCosmetics()
        {
            if (!PhotonNetwork.InRoom || _cosmeticsChannel == null) return;

            try
            {
                _cosmeticsChannel.SendMessage(BuildCosmeticsPayload(), false);
            }
            catch (Exception ex)
            {
                Logging.Warning($"[Cosmetics] NetChannel send failed: {ex.Message}");
            }
        }

        private void OnNetChannelMessage(NetChannelMessage message)
        {
            try
            {
                if (message == null || message.Sender == null || message.Sender.IsLocal) return;
                if (!message.TryGetValue(out Hashtable props) || props == null) return;

                string senderKey = !string.IsNullOrEmpty(message.Sender.UserId)
                    ? message.Sender.UserId
                    : message.Sender.ActorNumber.ToString();
                _remoteChannelProps[senderKey] = props;
                SyncRemotePlayers();
            }
            catch { }
        }

        private void SyncRemotePlayers()
        {
            if (!PhotonNetwork.InRoom) return;

            foreach (var rig in FindObjectsByType<VRRig>(FindObjectsSortMode.None))
            {
                if (rig == null || rig.isLocal || rig.isOfflineVRRig) continue;
                var creator = rig.Creator;
                if (creator == null) continue;

                string senderKey = !string.IsNullOrEmpty(creator.UserId)
                    ? creator.UserId
                    : creator.ActorNumber.ToString();

                if (_knownRemoteUserIds.Add(senderKey) && _cosmeticsChannel != null)
                {
                    try
                    {
                        _cosmeticsChannel.SendMessage(BuildCosmeticsPayload(), creator);
                    }
                    catch { }
                }

                if (!_remoteChannelProps.TryGetValue(senderKey, out Hashtable props) || props == null) continue;

                SyncRemoteSlot(rig, props, ["CustomHat", "Hat"], CosmeticSlot.Hat);
                SyncRemoteSlot(rig, props, ["CustomBadge", "Badge"], CosmeticSlot.Badge);
                SyncRemoteSlot(rig, props, ["CustomRHoldable", "Holdable"], CosmeticSlot.Holdable);
                SyncRemoteSlot(rig, props, ["CustomShirt", "Shirt"], CosmeticSlot.Shirt);
            }
        }

        private void SyncRemoteSlot(VRRig rig, Hashtable props, string[] propKeys, CosmeticSlot slot)
        {
            string desired = "";
            bool foundAny = false;
            foreach (var key in propKeys)
            {
                if (props.TryGetValue(key, out object val))
                {
                    foundAny = true;
                    string s = val as string ?? "";
                    if (!string.IsNullOrEmpty(s)) { desired = s; break; }
                }
            }
            if (!foundAny) return;

            if (!_remoteNames.TryGetValue(rig, out var slotNames))
            {
                slotNames = [];
                _remoteNames[rig] = slotNames;
            }
            if (!_remoteObjects.TryGetValue(rig, out var slotObjs))
            {
                slotObjs = [];
                _remoteObjects[rig] = slotObjs;
            }

            if (slotNames.TryGetValue(slot, out string current) && current == desired) return;

            if (slotObjs.TryGetValue(slot, out var oldList) && oldList != null)
            {
                foreach (var oldObj in oldList) if (oldObj != null) Destroy(oldObj);
            }
            slotObjs.Remove(slot);
            slotNames[slot] = desired;

            if (string.IsNullOrEmpty(desired)) return;

            var item = _items.FirstOrDefault(i => i.Slot == slot && string.Equals(i.Name, desired, StringComparison.OrdinalIgnoreCase));
            if (item == null) return;

            AssetBundle bundle = GetOrLoadBundle(item.FilePath);
            if (bundle == null) return;

            GameObject prefab = bundle.LoadAllAssets<GameObject>().FirstOrDefault();
            if (prefab == null) return;

            var spawned = new List<GameObject>();
            if (slot == CosmeticSlot.Holdable)
            {
                Transform palmL = FindBone(rig, "palm.01.L") ?? FindBone(rig, "hand.L") ?? rig.leftHandTransform;
                Transform palmR = FindBone(rig, "palm.01.R") ?? FindBone(rig, "hand.R") ?? rig.rightHandTransform;
                var hd = prefab.GetComponent<HoldableDescriptor>();
                if (hd != null)
                {
                    if (hd.rightHandObject != null && palmR != null)
                    {
                        var r = Instantiate(hd.rightHandObject);
                        foreach (var col in r.GetComponentsInChildren<Collider>(true)) Destroy(col);
                        r.transform.SetParent(palmR, false);
                        if (r.transform.localPosition.magnitude > 0.5f) r.transform.localPosition = Vector3.zero;
                        spawned.Add(r);
                    }
                    if (hd.leftHandObject != null && palmL != null)
                    {
                        var l = Instantiate(hd.leftHandObject);
                        foreach (var col in l.GetComponentsInChildren<Collider>(true)) Destroy(col);
                        l.transform.SetParent(palmL, false);
                        if (l.transform.localPosition.magnitude > 0.5f) l.transform.localPosition = Vector3.zero;
                        spawned.Add(l);
                    }
                }
                else if (palmR != null)
                {
                    var inst = Instantiate(prefab);
                    foreach (var col in inst.GetComponentsInChildren<Collider>(true)) Destroy(col);
                    inst.transform.SetParent(palmR, false);
                    if (inst.transform.localPosition.magnitude > 0.5f) inst.transform.localPosition = Vector3.zero;
                    spawned.Add(inst);
                }
            }
            else if (slot == CosmeticSlot.Shirt)
            {
                spawned.AddRange(SpawnShirtOnRig(rig, prefab));
            }
            else
            {
                Transform parent = GetSlotParent(rig, slot);
                GameObject inst = Instantiate(prefab);
                foreach (var col in inst.GetComponentsInChildren<Collider>(true)) Destroy(col);
                if (parent != null) inst.transform.SetParent(parent, false);
                spawned.Add(inst);
            }
            slotObjs[slot] = spawned;
        }

        private static List<GameObject> SpawnShirtOnRig(VRRig rig, GameObject prefab)
        {
            var spawned = new List<GameObject>();
            bool matchedAnyBone = false;

            foreach (var (childName, bone) in ShirtBoneMap)
            {
                Transform child = prefab.transform.Find(childName);
                if (child == null) continue;
                if (child.childCount == 0 && child.GetComponents<Component>().Length <= 1) continue;

                Transform targetBone = rig.GetBone(bone);
                if (targetBone == null && bone == GorillaRigBone.Body)
                    targetBone = FindBone(rig, "body");
                if (targetBone == null) continue;

                GameObject part = Instantiate(child.gameObject);
                foreach (var col in part.GetComponentsInChildren<Collider>(true)) Destroy(col);
                part.transform.SetParent(targetBone, false);
                part.transform.localPosition = child.localPosition;
                part.transform.localEulerAngles = child.localEulerAngles;
                part.transform.localScale = child.localScale;

                if (bone == GorillaRigBone.Head && (rig.isOfflineVRRig || rig.isLocal))
                {
                    SetLayerRecursively(part, 10);
                }

                spawned.Add(part);
                matchedAnyBone = true;
            }

            if (!matchedAnyBone)
            {
                GameObject root = Instantiate(prefab);
                foreach (var col in root.GetComponentsInChildren<Collider>(true)) Destroy(col);
                Transform bodyBone = rig.GetBone(GorillaRigBone.Body) ?? FindBone(rig, "body") ?? rig.transform;
                root.transform.SetParent(bodyBone, false);
                spawned.Add(root);
            }

            return spawned;
        }

        private static void SetLayerRecursively(GameObject obj, int layer)
        {
            if (obj == null) return;
            obj.layer = layer;
            foreach (Transform t in obj.transform)
                SetLayerRecursively(t.gameObject, layer);
        }

        private static Transform FindBone(VRRig rig, string boneName)
        {
            foreach (var t in rig.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == boneName) return t;
            }
            return null;
        }

        private static Transform GetSlotParent(VRRig rig, CosmeticSlot slot)
        {
            return slot switch
            {
                CosmeticSlot.Hat => FindBone(rig, "head") ?? (rig.headMesh != null ? rig.headMesh.transform : rig.transform),
                CosmeticSlot.Holdable => FindBone(rig, "palm.01.R") ?? FindBone(rig, "hand.R") ?? (rig.rightHandTransform != null ? rig.rightHandTransform : rig.transform),
                CosmeticSlot.Badge => FindBone(rig, "body") ?? rig.transform,
                CosmeticSlot.Shirt => FindBone(rig, "body") ?? rig.transform,
                _ => rig.transform
            };
        }

        private void ToggleEquipSelected()
        {
            if (_items.Count == 0)
            {
                _statusMessage = "No custom cosmetics found!";
                UpdateScreen();
                return;
            }

            ToggleEquipItem(_items[_selectedIndex]);
        }

        private void EquipItem(CosmeticItem item)
        {
            var rig = GorillaTagger.Instance?.offlineVRRig;
            if (rig == null)
            {
                _statusMessage = "<color=red>Player rig not ready</color>";
                return;
            }

            UnequipSlot(item.Slot);

            try
            {
                AssetBundle bundle = GetOrLoadBundle(item.FilePath);
                if (bundle == null)
                {
                    _statusMessage = $"<color=red>Failed to load {item.Name}</color>";
                    return;
                }

                if (item.Slot == CosmeticSlot.Material)
                {
                    Material mat = bundle.LoadAllAssets<Material>().FirstOrDefault();
                    if (mat == null)
                    {
                        var prefab = bundle.LoadAllAssets<GameObject>().FirstOrDefault();
                        mat = prefab?.GetComponentInChildren<Renderer>()?.sharedMaterial;
                    }

                    if (mat != null && rig.mainSkin != null)
                    {
                        if (_originalSkinMaterial == null) _originalSkinMaterial = rig.mainSkin.sharedMaterial;
                        rig.mainSkin.material = mat;
                        _equippedBundles[item.Slot] = bundle;
                        _equippedNames[item.Slot] = item.Name;
                        _statusMessage = $"<color=green>Equipped material: {item.Name}</color>";
                    }
                    else
                    {
                        _statusMessage = $"<color=red>No material in {item.Name}</color>";
                    }
                    return;
                }

                GameObject asset = bundle.LoadAllAssets<GameObject>().FirstOrDefault();
                if (asset == null)
                {
                    _statusMessage = $"<color=red>No prefab in {item.Name}</color>";
                    return;
                }

                var spawned = new List<GameObject>();

                if (item.Slot == CosmeticSlot.Holdable)
                {
                    Transform palmL = FindBone(rig, "palm.01.L") ?? FindBone(rig, "hand.L") ?? rig.leftHandTransform;
                    Transform palmR = FindBone(rig, "palm.01.R") ?? FindBone(rig, "hand.R") ?? rig.rightHandTransform;
                    bool showLeft = _holdableHand == HandMode.Both || _holdableHand == HandMode.Left;
                    bool showRight = _holdableHand == HandMode.Both || _holdableHand == HandMode.Right;

                    var holdableDes = asset.GetComponent<HoldableDescriptor>();
                    if (holdableDes != null)
                    {
                        if (showLeft && holdableDes.leftHandObject != null && palmL != null)
                        {
                            GameObject lObj = Instantiate(holdableDes.leftHandObject);
                            foreach (var col in lObj.GetComponentsInChildren<Collider>(true)) Destroy(col);
                            lObj.transform.SetParent(palmL, false);
                            if (lObj.transform.localPosition.magnitude > 0.5f) lObj.transform.localPosition = Vector3.zero;
                            spawned.Add(lObj);
                        }
                        if (showRight && holdableDes.rightHandObject != null && palmR != null)
                        {
                            GameObject rObj = Instantiate(holdableDes.rightHandObject);
                            foreach (var col in rObj.GetComponentsInChildren<Collider>(true)) Destroy(col);
                            rObj.transform.SetParent(palmR, false);
                            if (rObj.transform.localPosition.magnitude > 0.5f) rObj.transform.localPosition = Vector3.zero;
                            spawned.Add(rObj);
                        }
                    }
                    else
                    {
                        Transform targetPalm = _holdableHand == HandMode.Left ? palmL : palmR;
                        GameObject inst = Instantiate(asset);
                        foreach (var col in inst.GetComponentsInChildren<Collider>(true)) Destroy(col);
                        if (targetPalm != null)
                        {
                            inst.transform.SetParent(targetPalm, false);
                            if (inst.transform.localPosition.magnitude > 0.5f) inst.transform.localPosition = Vector3.zero;
                        }
                        spawned.Add(inst);
                    }
                }
                else if (item.Slot == CosmeticSlot.Shirt)
                {
                    spawned.AddRange(SpawnShirtOnRig(rig, asset));
                }
                else
                {
                    Transform parent = GetSlotParent(rig, item.Slot);
                    GameObject instance = Instantiate(asset);
                    instance.name = $"CustomCosmetic_{item.Slot}_{item.Name}";
                    foreach (var col in instance.GetComponentsInChildren<Collider>(true)) Destroy(col);
                    if (parent != null) instance.transform.SetParent(parent, false);
                    spawned.Add(instance);
                }

                _equippedObjects[item.Slot] = spawned;
                _equippedBundles[item.Slot] = bundle;
                _equippedNames[item.Slot] = item.Name;
                _statusMessage = $"<color=green>Equipped {item.Slot}: {item.Name}</color>";
            }
            catch (Exception ex)
            {
                Logging.Error($"[CosmeticsScreen] Error equipping {item.Name}: {ex}");
                _statusMessage = $"<color=red>Error: {ex.Message}</color>";
            }
        }

        private void UnequipSlot(CosmeticSlot slot)
        {
            if (slot == CosmeticSlot.Material && _originalSkinMaterial != null)
            {
                var rig = GorillaTagger.Instance?.offlineVRRig;
                if (rig != null && rig.mainSkin != null)
                {
                    rig.mainSkin.material = _originalSkinMaterial;
                }
            }

            if (_equippedObjects.TryGetValue(slot, out var objs) && objs != null)
            {
                foreach (var obj in objs)
                {
                    if (obj != null) Destroy(obj);
                }
            }
            _equippedObjects.Remove(slot);
            _equippedBundles.Remove(slot);
            _equippedNames.Remove(slot);
        }

        private void ClearAll()
        {
            foreach (CosmeticSlot slot in Enum.GetValues(typeof(CosmeticSlot))) UnequipSlot(slot);
            BroadcastNetworkedCosmetics();
            SaveEquippedState();
            OnCosmeticsChanged?.Invoke();
            _statusMessage = "Cleared all custom cosmetics.";
            UpdateScreen();
        }

        private void SaveOutfitPreset(int slotIndex)
        {
            string hat = _equippedNames.TryGetValue(CosmeticSlot.Hat, out var h) ? h : "";
            string badge = _equippedNames.TryGetValue(CosmeticSlot.Badge, out var b) ? b : "";
            string hold = _equippedNames.TryGetValue(CosmeticSlot.Holdable, out var hd) ? hd : "";
            string mat = _equippedNames.TryGetValue(CosmeticSlot.Material, out var m) ? m : "";
            string shirt = _equippedNames.TryGetValue(CosmeticSlot.Shirt, out var sh) ? sh : "";

            string serialized = string.Join("|", hat, badge, hold, mat, shirt);
            PlayerPrefs.SetString($"MonkeOS_Outfit_{slotIndex}", serialized);
            PlayerPrefs.Save();
            _statusMessage = $"Saved Outfit #{slotIndex + 1}!";
        }

        private void LoadOutfitPreset(int slotIndex)
        {
            string raw = PlayerPrefs.GetString($"MonkeOS_Outfit_{slotIndex}", "");
            if (string.IsNullOrEmpty(raw))
            {
                _statusMessage = $"Outfit #{slotIndex + 1} is empty.";
                return;
            }

            foreach (CosmeticSlot slot in Enum.GetValues(typeof(CosmeticSlot))) UnequipSlot(slot);

            string[] parts = raw.Split('|');
            CosmeticSlot[] order = [CosmeticSlot.Hat, CosmeticSlot.Badge, CosmeticSlot.Holdable, CosmeticSlot.Material, CosmeticSlot.Shirt];
            int loadedCount = 0;
            for (int i = 0; i < order.Length && i < parts.Length; i++)
            {
                string name = parts[i].Trim();
                if (string.IsNullOrEmpty(name)) continue;
                var item = _items.FirstOrDefault(it => it.Slot == order[i] && string.Equals(it.Name, name, StringComparison.OrdinalIgnoreCase));
                if (item != null)
                {
                    EquipItem(item);
                    loadedCount++;
                }
            }

            BroadcastNetworkedCosmetics();
            SaveEquippedState();
            OnCosmeticsChanged?.Invoke();
            _statusMessage = $"Loaded Outfit #{slotIndex + 1} ({loadedCount} items)!";
        }

        public override string GetContent()
        {
            StringBuilder str = new();

            if (_inPresetsMode)
            {
                str.AppendLine("<color=#ed6540>Outfit Presets (1-5)</color>");
                str.AppendLine(_statusMessage).AppendLine();

                for (int i = 0; i < PresetCount; i++)
                {
                    string raw = PlayerPrefs.GetString($"MonkeOS_Outfit_{i}", "");
                    var activeParts = raw.Split('|').Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
                    string summary = activeParts.Count > 0 ? string.Join(", ", activeParts) : "(empty)";
                    string marker = i == _selectedPreset ? "<color=#ed6540>></color> " : "  ";
                    str.AppendLine($"{marker}[{i + 1}] {summary}");
                }
                return str.ToString();
            }

            str.AppendLine($"Custom Cosmetics ({_items.Count}) | Hand: {_holdableHand}");
            str.AppendLine(_statusMessage).AppendLine();

            if (_items.Count == 0)
            {
                str.AppendLine("Folder: BepInEx/plugins/MonkeOS/CustomCosmetics");
                return str.ToString();
            }

            var current = _items[_selectedIndex];
            bool isEquipped = _equippedNames.TryGetValue(current.Slot, out string eq) && eq == current.Name;
            str.AppendLine($"Selected [{_selectedIndex + 1}/{_items.Count}]: {current.Name}");
            str.AppendLine($"Type: {current.Slot} {(isEquipped ? "<color=green>[EQUIPPED]</color>" : "")}");

            return str.ToString();
        }

        public override void ProcessScreen(KeyBinding key)
        {
            if (key == KeyBinding.option3)
            {
                _inPresetsMode = !_inPresetsMode;
                UpdateScreen();
                return;
            }

            if (_inPresetsMode)
            {
                if (key >= KeyBinding.one && key <= KeyBinding.five)
                {
                    _selectedPreset = (int)key - (int)KeyBinding.one;
                    LoadOutfitPreset(_selectedPreset);
                    UpdateScreen();
                    return;
                }

                if (key == KeyBinding.enter)
                {
                    SaveOutfitPreset(_selectedPreset);
                    UpdateScreen();
                    return;
                }

                if (key == KeyBinding.delete)
                {
                    PlayerPrefs.DeleteKey($"MonkeOS_Outfit_{_selectedPreset}");
                    PlayerPrefs.Save();
                    _statusMessage = $"Cleared Outfit #{_selectedPreset + 1}.";
                    UpdateScreen();
                }
                return;
            }

            switch (key)
            {
                case KeyBinding.one:
                    if (_items.Count > 0)
                    {
                        _selectedIndex = (_selectedIndex - 1 + _items.Count) % _items.Count;
                        UpdateScreen();
                    }
                    break;

                case KeyBinding.two:
                    if (_items.Count > 0)
                    {
                        _selectedIndex = (_selectedIndex + 1) % _items.Count;
                        UpdateScreen();
                    }
                    break;

                case KeyBinding.three:
                    _holdableHand = (HandMode)(((int)_holdableHand + 1) % 3);
                    _statusMessage = $"Holdable Hand: {_holdableHand}";
                    if (_equippedNames.TryGetValue(CosmeticSlot.Holdable, out string eqHold))
                    {
                        var holdItem = _items.FirstOrDefault(i => i.Slot == CosmeticSlot.Holdable && i.Name == eqHold);
                        if (holdItem != null) EquipItem(holdItem);
                    }
                    SaveEquippedState();
                    UpdateScreen();
                    break;

                case KeyBinding.enter:
                    ToggleEquipSelected();
                    break;

                case KeyBinding.option1:
                    ClearAll();
                    break;

                case KeyBinding.option2:
                    RefreshList();
                    _statusMessage = $"Refreshed ({_items.Count} cosmetics found)";
                    UpdateScreen();
                    break;
            }
        }
    }
}
