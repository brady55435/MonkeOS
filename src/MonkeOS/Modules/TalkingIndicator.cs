using Photon.Pun;
using Photon.Realtime;
using Photon.Voice.PUN;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace WhoIsTalking
{
    public class TalkingIndicator : MonoBehaviour
    {
        private VRRig _rig;
        private GorillaSpeakerLoudness _loudness;
        private PhotonVoiceView _voiceView;
        private TextMeshPro _label;
        private GameObject _speakerIconObj;
        private SpriteRenderer _speakerRenderer;
        private float _smoothPulse = 0.12f;

        private static Sprite _speakerSprite;
        private static TMP_FontAsset _gtagFont;
        private static readonly System.Reflection.FieldInfo _fpsField = HarmonyLib.AccessTools.Field(typeof(VRRig), "fps");

        private static TMP_FontAsset ResolveGtagFont(VRRig rig)
        {
            if (_gtagFont != null) return _gtagFont;

            if (rig != null)
            {
                var rigTmp = rig.GetComponentInChildren<TMP_Text>(true);
                if (rigTmp != null && rigTmp.font != null)
                {
                    _gtagFont = rigTmp.font;
                    return _gtagFont;
                }
            }

            foreach (var tmp in FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                if (tmp != null && tmp.font != null && tmp.font.name.IndexOf("Utopium", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _gtagFont = tmp.font;
                    return _gtagFont;
                }
            }

            return null;
        }

        public void Initialize(VRRig rig)
        {
            _rig = rig;
            _loudness = rig.GetComponentInChildren<GorillaSpeakerLoudness>(true);

            var textObj = new GameObject("NameLabel");
            textObj.transform.SetParent(transform, false);
            textObj.transform.localScale = Vector3.one * 0.35f;

            _label = textObj.AddComponent<TextMeshPro>();
            var gtagFont = ResolveGtagFont(rig);
            if (gtagFont != null) _label.font = gtagFont;
            _label.alignment = TextAlignmentOptions.Center;
            _label.fontSize = 2.4f;
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            _label.richText = true;
            _label.color = Color.white;
            _label.outlineWidth = 0.22f;
            _label.outlineColor = Color.black;
            if (_label.fontMaterial != null)
            {
                _label.fontMaterial.EnableKeyword("OUTLINE_ON");
                _label.fontMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
                _label.fontMaterial.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
                _label.fontMaterial.EnableKeyword("UNDERLAY_ON");
                _label.fontMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0, 0, 0, 0.85f));
                _label.fontMaterial.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.15f);
            }

            if (_speakerSprite == null)
            {
                _speakerSprite = CreateSpeakerSprite();
            }

            _speakerIconObj = new GameObject("SpeakerIcon");
            _speakerIconObj.transform.SetParent(transform, false);
            _speakerIconObj.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            _speakerIconObj.transform.localScale = Vector3.one * 0.12f;

            _speakerRenderer = _speakerIconObj.AddComponent<SpriteRenderer>();
            _speakerRenderer.sprite = _speakerSprite;
            _speakerRenderer.color = Color.white;
            _speakerIconObj.SetActive(false);
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (cam == null || cam.targetTexture != null) return;
            Vector3 dir = transform.position - cam.transform.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(dir, cam.transform.up);
            }
        }

        private static Camera ResolveActiveCamera()
        {
            Camera best = Camera.main;
            float bestDepth = best != null ? best.depth : float.NegativeInfinity;
            foreach (var c in Camera.allCameras)
            {
                if (c != null && c.isActiveAndEnabled && c.targetTexture == null && c.cullingMask != 0 && c.depth > bestDepth)
                {
                    best = c;
                    bestDepth = c.depth;
                }
            }
            return best;
        }

        private void LateUpdate()
        {
            if (!WhoIsTalkingManager.TagsEnabled || _rig == null || !_rig.gameObject.activeInHierarchy)
            {
                if (_label != null) _label.enabled = false;
                if (_speakerIconObj != null) _speakerIconObj.SetActive(false);
                return;
            }

            if (_label != null && !_label.enabled) _label.enabled = true;
            if (_label != null && _label.font == null)
            {
                var f = ResolveGtagFont(_rig);
                if (f != null) _label.font = f;
            }

            float rigScale = _rig.scaleFactor > 0.01f ? _rig.scaleFactor : 1f;
            float userScale = WhoIsTalkingManager.CurrentScaleMultiplier;
            transform.localScale = Vector3.one * (rigScale * userScale);

            Transform head = _rig.headMesh != null ? _rig.headMesh.transform : _rig.transform;
            float heightOffset = HasHatEquipped() ? 0.52f : 0.36f;
            transform.position = head.position + Vector3.up * (heightOffset * rigScale);

            Camera cam = ResolveActiveCamera();
            if (cam != null)
            {
                Vector3 dir = transform.position - cam.transform.position;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(dir, cam.transform.up);
                }
            }

            string playerName = _rig.playerNameVisible;
            if (string.IsNullOrEmpty(playerName))
            {
                playerName = _rig.Creator?.NickName ?? "Gorilla";
            }

            Color rigColor = _rig.playerColor;
            if (rigColor.maxColorComponent < 0.35f)
            {
                rigColor = Color.Lerp(rigColor, Color.white, 0.78f);
            }
            else if (rigColor.maxColorComponent < 0.65f)
            {
                rigColor = Color.Lerp(rigColor, Color.white, 0.35f);
            }
            string hexColor = ColorUtility.ToHtmlStringRGB(rigColor);
            if (WhoIsTalkingManager.HighlightModders && IsPlayerModding())
            {
                hexColor = "FF3333";
            }

            bool isSteam = false;
            if (WhoIsTalkingManager.ShowPlatformBadge)
            {
                try { isSteam = _rig.IsItemAllowed("S. FIRST LOGIN"); } catch { isSteam = false; }
            }
            string steamTag = isSteam ? " <color=#66CCFF>(steam)</color>" : "";

            int hz = 0;
            if (WhoIsTalkingManager.ShowHz && _fpsField != null)
            {
                try { hz = (int)_fpsField.GetValue(_rig); } catch { hz = 0; }
            }
            bool showHzLine = WhoIsTalkingManager.ShowHz && hz > 0;
            string hzLine = showHzLine ? $"<size=72%><color=#FFFFFF>{hz}Hz</color></size>\n" : "";

            _label.text = $"{hzLine}<color=#{hexColor}>{playerName}</color>{steamTag}";

            if (_loudness == null)
            {
                _loudness = _rig.GetComponentInChildren<GorillaSpeakerLoudness>(true);
            }
            if (_voiceView == null)
            {
                _voiceView = _rig.GetComponentInChildren<PhotonVoiceView>(true);
            }

            float loudnessVal = _loudness != null ? _loudness.Loudness : 0f;
            bool isTalking = (_loudness != null && (_loudness.IsSpeaking || loudnessVal > 0.01f))
                          || (_voiceView != null && _voiceView.IsSpeaking);

            if (_speakerIconObj != null)
            {
                _speakerIconObj.transform.localPosition = new Vector3(0f, showHzLine ? 0.21f : 0.15f, 0f);
                bool showSpeaker = WhoIsTalkingManager.VoiceIconEnabled && isTalking;
                _speakerIconObj.SetActive(showSpeaker);
                if (showSpeaker)
                {
                    float targetScale = Mathf.Clamp(0.12f + loudnessVal * 0.25f, 0.12f, 0.20f);
                    _smoothPulse = Mathf.Lerp(_smoothPulse, targetScale, Time.deltaTime * 14f);
                    _speakerIconObj.transform.localScale = Vector3.one * _smoothPulse;
                    if (_speakerRenderer != null) _speakerRenderer.color = Color.white;
                }
            }
        }

        private static readonly string[] ModMenuPropSignatures =
        [
            "iimenu", "stupid", "modmenu", "cheat", "genesis", "elux", "shiba",
            "obsidian", "violet", "jupiter", "steal", "voidmenu", "kman", "nxo",
            "malachi", "goldentrophy", "hamburbur", "chaotic", "prism"
        ];

        private bool IsPlayerModding()
        {
            if (!PhotonNetwork.InRoom || _rig?.Creator == null) return false;
            try
            {
                var creator = _rig.Creator;
                Player photonPlayer = null;
                foreach (var p in PhotonNetwork.PlayerList)
                {
                    if (p != null && (p.UserId == creator.UserId || p.ActorNumber == creator.ActorNumber))
                    {
                        photonPlayer = p;
                        break;
                    }
                }
                if (photonPlayer?.CustomProperties == null || photonPlayer.CustomProperties.Count == 0)
                    return false;

                foreach (var keyObj in photonPlayer.CustomProperties.Keys)
                {
                    if (keyObj is not string key || string.IsNullOrEmpty(key) || key == "didTutorial") continue;
                    string keyLower = key.ToLowerInvariant();
                    string valLower = photonPlayer.CustomProperties[keyObj] is string s ? s.ToLowerInvariant() : string.Empty;

                    foreach (string sig in ModMenuPropSignatures)
                    {
                        if (keyLower.Contains(sig) || (!string.IsNullOrEmpty(valLower) && valLower.Contains(sig)))
                            return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private bool HasHatEquipped()
        {
            if (_rig == null) return false;
            try
            {
                if (_rig.cosmeticSet?.items != null)
                {
                    foreach (var item in _rig.cosmeticSet.items)
                    {
                        if (!item.isNullItem && item.itemCategory == GorillaNetworking.CosmeticsController.CosmeticCategory.Hat)
                            return true;
                    }
                }
                if (_rig.inTryOnRoom && _rig.tryOnSet?.items != null)
                {
                    foreach (var item in _rig.tryOnSet.items)
                    {
                        if (!item.isNullItem && item.itemCategory == GorillaNetworking.CosmeticsController.CosmeticCategory.Hat)
                            return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static Sprite CreateSpeakerSprite()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var clear = new Color(0, 0, 0, 0);
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;

            void SetPx(int x, int y)
            {
                if (x >= 0 && x < size && y >= 0 && y < size)
                    pixels[y * size + x] = Color.white;
            }

            for (int x = 10; x <= 20; x++)
                for (int y = 24; y <= 40; y++)
                    SetPx(x, y);

            for (int x = 21; x <= 34; x++)
            {
                float t = (x - 21f) / 13f;
                int halfH = Mathf.RoundToInt(Mathf.Lerp(8f, 20f, t));
                for (int y = 32 - halfH; y <= 32 + halfH; y++)
                    SetPx(x, y);
            }

            float[] radii = [10f, 18f];
            foreach (float r in radii)
            {
                for (float deg = -48f; deg <= 48f; deg += 1.5f)
                {
                    float rad = deg * Mathf.Deg2Rad;
                    int cx = Mathf.RoundToInt(36f + Mathf.Cos(rad) * r);
                    int cy = Mathf.RoundToInt(32f + Mathf.Sin(rad) * r);
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                            SetPx(cx + dx, cy + dy);
                }
            }

            var outlined = (Color[])pixels.Clone();
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (pixels[y * size + x].a > 0.5f) continue;
                    bool nearWhite = false;
                    for (int dy = -4; dy <= 4 && !nearWhite; dy++)
                    {
                        for (int dx = -4; dx <= 4; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx >= 0 && nx < size && ny >= 0 && ny < size && pixels[ny * size + nx].a > 0.5f)
                            {
                                nearWhite = true;
                                break;
                            }
                        }
                    }
                    if (nearWhite) outlined[y * size + x] = Color.black;
                }
            }

            tex.SetPixels(outlined);
            tex.filterMode = FilterMode.Point;
            tex.Apply();

            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
