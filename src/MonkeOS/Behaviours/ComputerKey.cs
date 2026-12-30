using GorillaComputer.Models;
using GorillaNetworking;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace GorillaComputer.Behaviours
{
    [DisallowMultipleComponent]
    internal class ComputerKey : MonoBehaviour
    {
        public Computer Computer;

        public static Action<ComputerKey, bool> OnKeyClicked;

        private const float Debounce = 0.1f;

        private const float KeyBump = 0.15f;

        private const float ColliderBump = 9f / 8f;

        public KeyBinding Binding;

        public AudioClip ClickSound;

        private BoxCollider Collider => GetComponent<BoxCollider>();

        private readonly List<MeshRenderer> _keyRenderers = [];
        private readonly List<Material> _originalMaterials = [];
        private Material _unpressedMaterial;
        private Material _pressedMaterial;

        private Vector3 centre;

        private Vector3 localPosition;

        private float _clickTime;

        private Color _baseColor = Color.white;
        private Color _pressedColor = new Color(0.715f, 0.7f, 0.7f);

        private void CacheKeyRenderers()
        {
            if (_keyRenderers.Count > 0) return;
            foreach (var mr in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                if (mr.GetComponent<TMP_Text>() != null || mr.GetComponent<TextMesh>() != null) continue;
                _keyRenderers.Add(mr);
                _originalMaterials.Add(mr.sharedMaterial);
            }
        }

        private static Material CreateSolidKeyMaterial(Color c)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", null);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            return mat;
        }

        private void ApplyMaterial(Material mat)
        {
            CacheKeyRenderers();
            for (int i = 0; i < _keyRenderers.Count; i++)
            {
                if (_keyRenderers[i] != null)
                    _keyRenderers[i].material = mat;
            }
        }

        private void ApplyColor(Color c)
        {
            CacheKeyRenderers();
            for (int i = 0; i < _keyRenderers.Count; i++)
            {
                var r = _keyRenderers[i];
                if (r == null || r.material == null) continue;
                if (r.material.HasProperty("_Color")) r.material.color = c;
                if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", c);
            }
        }

        public void SetKeyColor(Color baseColor)
        {
            _baseColor = baseColor;
            Color.RGBToHSV(baseColor, out float h, out float s, out float _);
            _pressedColor = Color.HSVToRGB(h, s, 0.6f);

            _unpressedMaterial = CreateSolidKeyMaterial(_baseColor);
            _pressedMaterial = CreateSolidKeyMaterial(_pressedColor);
            ApplyMaterial(_unpressedMaterial);
        }

        public void ResetKeyColor()
        {
            CacheKeyRenderers();
            _unpressedMaterial = null;
            _pressedMaterial = null;
            _baseColor = Color.white;
            _pressedColor = new Color(0.715f, 0.7f, 0.7f);
            for (int i = 0; i < _keyRenderers.Count; i++)
            {
                if (_keyRenderers[i] != null && i < _originalMaterials.Count && _originalMaterials[i] != null)
                {
                    _keyRenderers[i].sharedMaterial = _originalMaterials[i];
                }
            }
        }

        public void Awake()
        {
            if (TryGetComponent(out GorillaKeyboardButton button))
            {
                if (!Enum.TryParse(button.Binding.ToString(), true, out Binding))
                {
                    Destroy(this);
                    return;
                }
                Destroy(button);
            }

            gameObject.layer = (int)UnityLayer.GorillaInteractable;

            CacheKeyRenderers();
            ApplyColor(_baseColor);

            if (Collider != null)
            {
                Collider.isTrigger = true;
                centre = Collider.center;
            }

            localPosition = transform.localPosition;
        }

        public void OnTriggerEnter(Collider collider)
        {
            if (Time.realtimeSinceStartup > _clickTime + Debounce && collider.TryGetComponent(out GorillaTriggerColliderHandIndicator component))
            {
                _clickTime = Time.realtimeSinceStartup;

                GorillaTagger.Instance.StartVibration(component.isLeftHand, GorillaTagger.Instance.tapHapticStrength / 2f, GorillaTagger.Instance.tapHapticDuration);

                AnimateKey(true);

                OnKeyClicked?.Invoke(this, component.isLeftHand);
            }
        }

        public void OnTriggerExit(Collider collider)
        {
            if (collider.GetComponent<GorillaTriggerColliderHandIndicator>())
            {
                AnimateKey(false);
            }
        }

        private void AnimateKey(bool isBumped)
        {
            if (isBumped)
            {
                if (_pressedMaterial != null) ApplyMaterial(_pressedMaterial);
                else ApplyColor(_pressedColor);
                transform.localPosition = localPosition - Vector3.up * KeyBump;
                if (Collider != null) Collider.center = centre - Vector3.forward * KeyBump / ColliderBump;
            }
            else
            {
                if (_unpressedMaterial != null) ApplyMaterial(_unpressedMaterial);
                else ApplyColor(_baseColor);
                transform.localPosition = localPosition;
                if (Collider != null) Collider.center = centre;
            }
        }
    }
}
