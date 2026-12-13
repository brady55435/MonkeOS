using ExitGames.Client.Photon;
using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using GorillaComputer.Tools;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GorillaComputer.Screens
{
    internal class CosmeticsScreen : ComputerScreen
    {
        public override string Title => "Cosmetics";
        public override string Summary => "[1/2] Browse | [ENTER] Equip | [3] Hand\n[OPT 1] Clear | [OPT 2] Refresh";

        public static CosmeticsScreen Instance { get; private set; }
        public static event Action OnCosmeticsChanged;

        public enum CosmeticSlot { Hat, Badge, Holdable, Material }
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

        private readonly Dictionary<CosmeticSlot, List<GameObject>> _equippedObjects = [];
        private readonly Dictionary<CosmeticSlot, AssetBundle> _equippedBundles = [];
        private readonly Dictionary<CosmeticSlot, string> _equippedNames = [];
        private Material _originalSkinMaterial;

        private readonly Dictionary<VRRig, Dictionary<CosmeticSlot, List<GameObject>>> _remoteObjects = [];
        private readonly Dictionary<VRRig, Dictionary<CosmeticSlot, string>> _remoteNames = [];
        private readonly Dictionary<string, AssetBundle> _sharedBundles = [];
        private float _nextNetSyncTime;
        private bool _wasInRoom;

        private string _statusMessage = "Drop .hat/.badge/.holdable/.material in CustomCosmetics/";

        private static string CosmeticsFolder => Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "CustomCosmetics");

        public void Awake()
        {
            Instance = this;
            RefreshList();
        }

        private void Update()
        {
            bool inRoom = PhotonNetwork.InRoom;
            if (inRoom && !_wasInRoom)
            {
                BroadcastNetworkedCosmetics();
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
            UpdateScreen();
            OnCosmeticsChanged?.Invoke();
        }

        private AssetBundle GetOrLoadBundle(string filePath)
        {
            if (_sharedBundles.TryGetValue(filePath, out var bundle) && bundle != null) return bundle;
            bundle = AssetBundle.LoadFromFile(filePath);
            if (bundle != null) _sharedBundles[filePath] = bundle;
            return bundle;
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

            string[] exts = [".hat", ".badge", ".holdable", ".material", ".cmat"];
            var files = Directory.GetFiles(CosmeticsFolder, "*.*", SearchOption.AllDirectories)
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
        }

        private void BroadcastNetworkedCosmetics()
        {
            if (!PhotonNetwork.InRoom || PhotonNetwork.LocalPlayer == null) return;

            string hat = _equippedNames.TryGetValue(CosmeticSlot.Hat, out var h) ? h : "";
            string badge = _equippedNames.TryGetValue(CosmeticSlot.Badge, out var b) ? b : "";
            string hold = _equippedNames.TryGetValue(CosmeticSlot.Holdable, out var hd) ? hd : "";
            string mat = _equippedNames.TryGetValue(CosmeticSlot.Material, out var m) ? m : "";

            string rHold = (_holdableHand == HandMode.Both || _holdableHand == HandMode.Right) ? hold : "";
            string lHold = (_holdableHand == HandMode.Both || _holdableHand == HandMode.Left) ? hold : "";

            var props = new Hashtable
            {
                ["Hat"] = hat,
                ["Badge"] = badge,
                ["Holdable"] = hold,
                ["Material"] = mat,
                ["CustomHat"] = hat,
                ["CustomBadge"] = badge,
                ["CustomRHoldable"] = rHold,
                ["CustomLHoldable"] = lHold,
                ["CustomMaterial"] = mat
            };
            PhotonNetwork.LocalPlayer.SetCustomProperties(props);
        }

        private void SyncRemotePlayers()
        {
            if (!PhotonNetwork.InRoom) return;

            foreach (var rig in FindObjectsByType<VRRig>(FindObjectsSortMode.None))
            {
                if (rig == null || rig.isLocal || rig.isOfflineVRRig) continue;
                var creator = rig.Creator;
                if (creator == null) continue;

                Player photonPlayer = PhotonNetwork.PlayerListOthers.FirstOrDefault(p => p.UserId == creator.UserId || p.ActorNumber == creator.ActorNumber);
                if (photonPlayer?.CustomProperties == null) continue;

                SyncRemoteSlot(rig, photonPlayer.CustomProperties, ["CustomHat", "Hat"], CosmeticSlot.Hat);
                SyncRemoteSlot(rig, photonPlayer.CustomProperties, ["CustomBadge", "Badge"], CosmeticSlot.Badge);
                SyncRemoteSlot(rig, photonPlayer.CustomProperties, ["CustomRHoldable", "Holdable"], CosmeticSlot.Holdable);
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

            if (!_sharedBundles.TryGetValue(item.FilePath, out var bundle) || bundle == null)
            {
                bundle = AssetBundle.LoadFromFile(item.FilePath);
                if (bundle != null) _sharedBundles[item.FilePath] = bundle;
            }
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
                    Logging.Info($"[CosmeticsScreen] Equip holdable '{item.Name}': descriptor={(holdableDes != null ? holdableDes.Name : "NULL")}, palmL={(palmL != null ? palmL.name : "NULL")}, palmR={(palmR != null ? palmR.name : "NULL")}, mode={_holdableHand}");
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
            _statusMessage = "Cleared all custom cosmetics.";
            UpdateScreen();
        }

        public override string GetContent()
        {
            StringBuilder str = new();

            str.AppendLine($"Custom Cosmetics ({_items.Count}) | Hand: {_holdableHand}");
            str.AppendLine(_statusMessage).AppendLine();

            if (_items.Count == 0)
            {
                str.AppendLine("Folder: BepInEx/plugins/GorillaComputer/CustomCosmetics");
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
