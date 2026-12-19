using System.Collections.Generic;
using UnityEngine;

namespace WhoIsTalking
{
    public class WhoIsTalkingManager : MonoBehaviour
    {
        public static bool TagsEnabled { get; private set; } = true;
        public static bool VoiceIconEnabled { get; private set; } = true;
        public static bool ShowPlatformBadge { get; private set; } = true;
        public static bool ShowHz { get; private set; } = true;
        public static bool HighlightModders { get; private set; } = true;
        public static int TagScaleIndex { get; private set; } = 1;

        private static readonly float[] ScaleValues = [0.8f, 1.0f, 1.25f];
        private static readonly string[] ScaleLabels = ["Small", "Normal", "Large"];

        public static float CurrentScaleMultiplier => ScaleValues[Mathf.Clamp(TagScaleIndex, 0, ScaleValues.Length - 1)];
        public static string CurrentScaleName => ScaleLabels[Mathf.Clamp(TagScaleIndex, 0, ScaleLabels.Length - 1)];

        private readonly Dictionary<VRRig, TalkingIndicator> _indicators = new();
        private float _nextScanTime;

        private void Awake()
        {
            TagsEnabled = PlayerPrefs.GetInt("MonkeOS_TagsEnabled", 1) == 1;
            VoiceIconEnabled = PlayerPrefs.GetInt("MonkeOS_VoiceIconEnabled", 1) == 1;
            ShowPlatformBadge = PlayerPrefs.GetInt("MonkeOS_PlatformBadge", 1) == 1;
            ShowHz = PlayerPrefs.GetInt("MonkeOS_ShowHz", 1) == 1;
            HighlightModders = PlayerPrefs.GetInt("MonkeOS_HighlightModders", 1) == 1;
            TagScaleIndex = Mathf.Clamp(PlayerPrefs.GetInt("MonkeOS_TagScale", 1), 0, ScaleValues.Length - 1);
            GorillaComputer.Tools.Logging.Info("[WhoIsTalking] Manager initialized!");
        }

        public static void SetTagsEnabled(bool value)
        {
            TagsEnabled = value;
            PlayerPrefs.SetInt("MonkeOS_TagsEnabled", value ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetVoiceIconEnabled(bool value)
        {
            VoiceIconEnabled = value;
            PlayerPrefs.SetInt("MonkeOS_VoiceIconEnabled", value ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetShowPlatformBadge(bool value)
        {
            ShowPlatformBadge = value;
            PlayerPrefs.SetInt("MonkeOS_PlatformBadge", value ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetShowHz(bool value)
        {
            ShowHz = value;
            PlayerPrefs.SetInt("MonkeOS_ShowHz", value ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetHighlightModders(bool value)
        {
            HighlightModders = value;
            PlayerPrefs.SetInt("MonkeOS_HighlightModders", value ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void CycleTagScale()
        {
            TagScaleIndex = (TagScaleIndex + 1) % ScaleValues.Length;
            PlayerPrefs.SetInt("MonkeOS_TagScale", TagScaleIndex);
            PlayerPrefs.Save();
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < _nextScanTime) return;
            _nextScanTime = Time.realtimeSinceStartup + 0.5f;

            var activeRigs = new HashSet<VRRig>(FindObjectsByType<VRRig>(FindObjectsSortMode.None));

            var toRemove = new List<VRRig>();
            foreach (var kvp in _indicators)
            {
                if (kvp.Key == null || kvp.Value == null || !activeRigs.Contains(kvp.Key))
                {
                    if (kvp.Value != null) Destroy(kvp.Value.gameObject);
                    toRemove.Add(kvp.Key);
                }
            }
            foreach (var rig in toRemove)
            {
                _indicators.Remove(rig);
            }

            foreach (var rig in activeRigs)
            {
                if (rig == null || rig.isLocal || rig.isOfflineVRRig) continue;
                if (_indicators.ContainsKey(rig)) continue;

                var obj = new GameObject("WhoIsTalkingIndicator");
                DontDestroyOnLoad(obj);
                var indicator = obj.AddComponent<TalkingIndicator>();
                indicator.Initialize(rig);
                _indicators[rig] = indicator;
                GorillaComputer.Tools.Logging.Info($"[WhoIsTalking] Attached nametag to rig '{rig.name}' ({rig.playerNameVisible})");
            }
        }
    }
}
