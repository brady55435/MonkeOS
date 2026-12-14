using System.Threading.Tasks;
using ComputerInterface.Behaviors;
using ComputerInterface.Enumerations;
using Photon.Pun;
using TMPro;
using UnityEngine;

namespace ComputerInterface.Models;

public class CustomKeyboardButton : GorillaTriggerBox {
    private Color _pressedColor = new(0.5f, 0.5f, 0.5f);

    public EKeyboardButton KeyboardButton { get; private set; }

    private bool _isOnCooldown;

    private Material _material;
    private Color _originalColor;

    private BoxCollider _collider;
    private bool _isBumped;

    private void Awake() {
        enabled = false;
        MeshRenderer mr = transform.GetComponentInChildren<MeshRenderer>();
        if (mr != null) {
            _material = mr.material;
            _originalColor = _material.HasProperty("_Color") ? _material.color : (_material.HasProperty("_BaseColor") ? _material.GetColor("_BaseColor") : Color.white);
        }
        _collider = GetComponent<BoxCollider>();
    }

    public void InitializeCustomButton(EKeyboardButton keyboardButton, TextMeshPro keyboardTextMesh = null) {
        KeyboardButton = keyboardButton;

        if (_collider != null && !_collider.enabled)
            _collider.enabled = true;
        enabled = true;
    }

    public void InitializeCustomButton(EKeyboardButton keyboardButton, TextMeshPro keyboardTextMesh, string text) {
        InitializeCustomButton(keyboardButton, keyboardTextMesh);

        Component localizedTextComponent = keyboardTextMesh.transform.GetComponent(nameof(LocalizedText));
        if (localizedTextComponent != null)
            Destroy(localizedTextComponent);

        keyboardTextMesh.text = text;
    }

    private void ApplyMaterialColor(Color c) {
        if (_material == null) return;
        if (_material.HasProperty("_Color")) _material.color = c;
        if (_material.HasProperty("_BaseColor")) _material.SetColor("_BaseColor", c);
    }

    public void InitializeCustomButton(EKeyboardButton keyboardButton, TextMeshPro keyboardTextMesh, string text, Color buttonColor) {
        InitializeCustomButton(keyboardButton, keyboardTextMesh, text);

        if (_material == null) {
            _originalColor = buttonColor;

            Renderer baseRenderer = transform.Find("Cube")?.GetComponent<Renderer>() ?? GetComponentInChildren<Renderer>();
            if (baseRenderer != null) {
                _material = baseRenderer.material;
                ApplyMaterialColor(buttonColor);
            }
        } else {
            ApplyMaterialColor(buttonColor);
            _originalColor = buttonColor;
        }

        Color.RGBToHSV(buttonColor, out float h, out float s, out float _);
        _pressedColor = Color.HSVToRGB(h, s, 0.6f);
    }

    private async void OnTriggerEnter(Collider collider) {
        if (!collider.TryGetComponent(out GorillaTriggerColliderHandIndicator colliderHandIndicator))
            return;

        if (_isOnCooldown)
            return;
        _isOnCooldown = true;

        BumpInButton();
        Main.Singleton.PressKeyboardButton(this, colliderHandIndicator.isLeftHand);
        GorillaTagger.Instance.StartVibration(colliderHandIndicator.isLeftHand, GorillaTagger.Instance.tapHapticStrength / 2f, GorillaTagger.Instance.tapHapticDuration);
        if (NetworkSystem.Instance.InRoom && GorillaTagger.Instance.myVRRig != null)
            GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", RpcTarget.Others, 66, colliderHandIndicator.isLeftHand, 0.1f);

        await Task.Delay(Constants.KeyboardButtonPressCooldown);
        _isOnCooldown = false;
    }

    private void OnTriggerExit(Collider collider) {
        if (collider.GetComponent<GorillaTriggerColliderHandIndicator>() == null)
            return;

        BumpOutButton();
    }

    private void BumpInButton() {
        if (_isBumped)
            return;

        _isBumped = true;
        Vector3 localPosition = transform.localPosition;
        localPosition.y -= Constants.KeyboardButtonBumpAmount;
        transform.localPosition = localPosition;
        if (_collider != null)
            _collider.center -= new Vector3(0, 0, Constants.KeyboardButtonBumpAmount / 1.125f);

        ApplyMaterialColor(_pressedColor);
    }

    private void BumpOutButton() {
        if (!_isBumped)
            return;

        _isBumped = false;
        Vector3 localPosition = transform.localPosition;
        localPosition.y += Constants.KeyboardButtonBumpAmount;
        transform.localPosition = localPosition;
        if (_collider != null)
            _collider.center += new Vector3(0, 0, Constants.KeyboardButtonBumpAmount / 1.125f);

        ApplyMaterialColor(_originalColor);
    }
}