using System.Collections.Generic;
using UnityEngine;

namespace WhoIsTalking
{
    public class WhoIsTalkingManager : MonoBehaviour
    {
        private readonly Dictionary<VRRig, TalkingIndicator> _indicators = new();
        private float _nextScanTime;

        private void Update()
        {
            if (Time.realtimeSinceStartup < _nextScanTime) return;
            _nextScanTime = Time.realtimeSinceStartup + 0.5f;

            var activeRigs = new HashSet<VRRig>(FindObjectsByType<VRRig>(FindObjectsSortMode.None));

            var toRemove = new List<VRRig>();
            foreach (var kvp in _indicators)
            {
                if (kvp.Key == null || !activeRigs.Contains(kvp.Key))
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
                var indicator = obj.AddComponent<TalkingIndicator>();
                indicator.Initialize(rig);
                _indicators[rig] = indicator;
            }
        }
    }
}
