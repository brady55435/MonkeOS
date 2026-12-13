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
    typeof(CustomMaterialsWardrobe))]

namespace GorillaComputer.Behaviours
{
    internal abstract class CustomCosmeticWardrobeBase : WardrobeCategory
    {
        protected abstract CosmeticsScreen.CosmeticSlot Slot { get; }

        private readonly Dictionary<CosmeticWardrobeSelection, GameObject> _previews = [];

        public void Awake()
        {
            CosmeticsScreen.OnCosmeticsChanged += UpdateCosmetics;
        }

        public void OnDestroy()
        {
            CosmeticsScreen.OnCosmeticsChanged -= UpdateCosmetics;
            ClearAllPreviews();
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
                GameObject prefab = CosmeticsScreen.Instance.GetPreviewAsset(item);
                if (prefab != null)
                {
                    GameObject holder = new GameObject($"CustomWardrobePreview_{item.Name}");
                    holder.transform.SetParent(selection.displayHead.transform, false);
                    holder.transform.localPosition = new Vector3(0f, 0.24f, 0.06f);
                    holder.transform.localRotation = Quaternion.identity;

                    GameObject preview = Instantiate(prefab, holder.transform, false);
                    foreach (var col in preview.GetComponentsInChildren<Collider>(true)) Destroy(col);
                    preview.transform.localPosition = Vector3.zero;
                    preview.transform.localRotation = Quaternion.identity;

                    var renderers = preview.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length > 0)
                    {
                        Bounds b = renderers[0].bounds;
                        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

                        float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                        if (maxDim > 0.001f)
                        {
                            float targetSize = 0.26f;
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
            if (selection != null && _previews.TryGetValue(selection, out var old) && old != null)
            {
                Destroy(old);
            }
            if (selection != null) _previews.Remove(selection);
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
}
