using GorillaComputer.Behaviours;
using GorillaComputer.Screens;
using GorillaLibrary.Wardrobe.Attributes;
using GorillaLibrary.Wardrobe.Behaviours;
using System.Collections.Generic;
using UnityEngine;
using static CosmeticWardrobe;

[assembly: ModdedWardrobeSection("CUSTOM",
    typeof(CustomHoldablesWardrobe),
    typeof(CustomHatsWardrobe),
    typeof(CustomBadgesWardrobe),
    typeof(CustomMaterialsWardrobe),
    typeof(CustomShirtsWardrobe))]

namespace GorillaComputer.Behaviours
{
    internal abstract class CustomCosmeticWardrobeBase : WardrobeCategory
    {
        protected abstract CosmeticsScreen.CosmeticSlot Slot { get; }

        private readonly Dictionary<CosmeticWardrobeSelection, GameObject> _previews = [];

        public void Awake()
        {
            CosmeticsScreen.OnCosmeticsChanged += OnCosmeticsUpdated;
        }

        public void OnDisable()
        {
            ClearAllPreviews();
        }

        public void OnDestroy()
        {
            CosmeticsScreen.OnCosmeticsChanged -= OnCosmeticsUpdated;
            ClearAllPreviews();
        }

        private void OnCosmeticsUpdated()
        {
            if (isActiveAndEnabled)
                UpdateCosmetics();
        }

        private List<CosmeticsScreen.CosmeticItem> GetItems()
        {
            return CosmeticsScreen.Instance != null
                ? CosmeticsScreen.Instance.GetItemsForSlot(Slot)
                : [];
        }

        public override int GetSize() => GetItems().Count;

        public override void ApplyCosmetic(CosmeticWardrobeSelection selection, int index)
        {
            ClearPreview(selection);

            if (selection.displayHead != null)
            {
                try { selection.displayHead.SetCosmeticActiveArray([], []); } catch { }
            }

            var items = GetItems();
            if (index < 0 || index >= items.Count)
            {
                selection.selectButton.enabled = false;
                selection.selectButton.isOn = false;
                selection.selectButton.UpdateColor();
                return;
            }

            var item = items[index];
            bool equipped = CosmeticsScreen.Instance != null && CosmeticsScreen.Instance.IsItemEquipped(item);

            selection.selectButton.enabled = true;
            selection.selectButton.isOn = equipped;
            selection.selectButton.UpdateColor();

            if (selection.displayHead != null && CosmeticsScreen.Instance != null)
            {
                try
                {
                    GameObject prefab = CosmeticsScreen.Instance.GetPreviewAsset(item);
                    if (prefab != null)
                    {
                        GameObject holder = new GameObject($"CustomWardrobePreview_{item.Name}");
                        holder.transform.SetParent(selection.displayHead.transform, false);
                        holder.transform.localPosition = Slot switch
                        {
                            CosmeticsScreen.CosmeticSlot.Holdable => new Vector3(-0.2146f, 0.0349f, 0.0441f),
                            CosmeticsScreen.CosmeticSlot.Shirt => new Vector3(0f, -0.05f, 0f),
                            CosmeticsScreen.CosmeticSlot.Badge => new Vector3(0f, 0.16f, 0.05f),
                            _ => new Vector3(0f, 0.27f, 0.04f)
                        };
                        holder.transform.localRotation = Quaternion.identity;

                        GameObject preview = Instantiate(prefab, holder.transform, false);
                        foreach (var col in preview.GetComponentsInChildren<Collider>(true)) Destroy(col);
                        preview.transform.localPosition = Vector3.zero;
                        preview.transform.localRotation = Slot == CosmeticsScreen.CosmeticSlot.Shirt
                            ? Quaternion.Euler(0f, 180f, 0f)
                            : Quaternion.identity;

                        if (Slot == CosmeticsScreen.CosmeticSlot.Shirt)
                        {
                            string[] armBones = ["LeftUpperArm", "RightUpperArm", "LeftLowerArm", "RightLowerArm", "LeftHand", "RightHand"];
                            foreach (string bone in armBones)
                            {
                                var arm = preview.transform.Find(bone);
                                if (arm != null) DestroyImmediate(arm.gameObject);
                            }
                        }

                        var renderers = preview.GetComponentsInChildren<Renderer>(true);
                        if (renderers.Length > 0)
                        {
                            Bounds b = renderers[0].bounds;
                            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

                            // Stand holdables straight up vertically on the Wardrobe display head
                            if (Slot == CosmeticsScreen.CosmeticSlot.Holdable)
                            {
                                if (b.size.x > b.size.y && b.size.x >= b.size.z)
                                    preview.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                                else if (b.size.z > b.size.y && b.size.z >= b.size.x)
                                    preview.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                                b = renderers[0].bounds;
                                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                            }

                            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                            if (maxDim > 0.001f)
                            {
                                float targetSize = Slot switch
                                {
                                    CosmeticsScreen.CosmeticSlot.Shirt => 0.22f,
                                    CosmeticsScreen.CosmeticSlot.Hat => 0.20f,
                                    _ => 0.15f
                                };
                                float scaleFactor = targetSize / maxDim;
                                preview.transform.localScale *= scaleFactor;

                                b = renderers[0].bounds;
                                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                                Vector3 worldOffset = holder.transform.position - b.center;
                                preview.transform.position += worldOffset;
                            }
                        }

                        _previews[selection] = holder;
                    }
                }
                catch (System.Exception ex)
                {
                    Tools.Logging.Warning($"[Wardrobe] Preview failed for '{item.Name}': {ex.Message}");
                }
            }
        }

        public override void ResetCosmetic(CosmeticWardrobeSelection selection)
        {
            ClearPreview(selection);
            if (selection?.displayHead != null)
            {
                try { selection.displayHead.SetCosmeticActiveArray([], []); } catch { }
            }
        }

        public override void SelectCosmetic(int index)
        {
            var items = GetItems();
            if (index < 0 || index >= items.Count || CosmeticsScreen.Instance == null) return;
            CosmeticsScreen.Instance.ToggleEquipItem(items[index]);
            UpdateCosmetics();
        }

        private void ClearPreview(CosmeticWardrobeSelection selection)
        {
            if (selection == null) return;
            if (_previews.TryGetValue(selection, out var old) && old != null)
            {
                Destroy(old);
            }
            _previews.Remove(selection);

            if (selection.displayHead != null)
            {
                var headTr = selection.displayHead.transform;
                for (int i = headTr.childCount - 1; i >= 0; i--)
                {
                    var child = headTr.GetChild(i);
                    if (child != null && child.name.StartsWith("CustomWardrobePreview_"))
                        Destroy(child.gameObject);
                }
            }
        }

        private void ClearAllPreviews()
        {
            foreach (var kv in _previews)
            {
                if (kv.Value != null) Destroy(kv.Value);
            }
            _previews.Clear();
        }
    }

    internal class CustomHoldablesWardrobe : CustomCosmeticWardrobeBase
    {
        public override string Title => "HOLD";
        protected override CosmeticsScreen.CosmeticSlot Slot => CosmeticsScreen.CosmeticSlot.Holdable;
    }

    internal class CustomHatsWardrobe : CustomCosmeticWardrobeBase
    {
        public override string Title => "HATS";
        protected override CosmeticsScreen.CosmeticSlot Slot => CosmeticsScreen.CosmeticSlot.Hat;
    }

    internal class CustomBadgesWardrobe : CustomCosmeticWardrobeBase
    {
        public override string Title => "BADGE";
        protected override CosmeticsScreen.CosmeticSlot Slot => CosmeticsScreen.CosmeticSlot.Badge;
    }

    internal class CustomMaterialsWardrobe : CustomCosmeticWardrobeBase
    {
        public override string Title => "MAT";
        protected override CosmeticsScreen.CosmeticSlot Slot => CosmeticsScreen.CosmeticSlot.Material;
    }

    internal class CustomShirtsWardrobe : CustomCosmeticWardrobeBase
    {
        public override string Title => "SHIRT";
        protected override CosmeticsScreen.CosmeticSlot Slot => CosmeticsScreen.CosmeticSlot.Shirt;
    }
}
