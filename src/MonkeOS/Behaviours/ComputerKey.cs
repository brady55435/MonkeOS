using GorillaComputer.Models;
using GorillaNetworking;
using System;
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

        private MeshRenderer Renderer => GetComponent<MeshRenderer>();

        private BoxCollider Collider => GetComponent<BoxCollider>();

        private Vector3 centre;

        private Vector3 localPosition;

        private float _clickTime;

        private Color _baseColor = Color.white;
        private Color _pressedColor = new Color(0.715f, 0.7f, 0.7f);

        private void ApplyColor(Color c)
        {
            var r = Renderer;
            if (r == null || r.material == null) return;
            if (r.material.HasProperty("_Color")) r.material.color = c;
            if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", c);
        }

        public void SetKeyColor(Color baseColor)
        {
            _baseColor = baseColor;
            Color.RGBToHSV(baseColor, out float h, out float s, out float _);
            _pressedColor = Color.HSVToRGB(h, s, 0.6f);
            ApplyColor(_baseColor);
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
                ApplyColor(_pressedColor);
                transform.localPosition = localPosition - Vector3.up * KeyBump;
                if (Collider != null) Collider.center = centre - Vector3.forward * KeyBump / ColliderBump;
            }
            else
            {
                ApplyColor(_baseColor);
                transform.localPosition = localPosition;
                if (Collider != null) Collider.center = centre;
            }
        }
    }
}
