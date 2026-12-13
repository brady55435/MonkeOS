using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using GorillaComputer.Utilities;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace GorillaComputer.Screens
{
    internal class ModdedScreen : ComputerScreen
    {
        public override string Title => "Modded";
        public override string Summary => "[ENTER / OPT 1] Toggle Modded | [1-4] Mode\n[OPT 2] Quick-Join Modded | [OPT 3] Next Code";

        public static bool ModdedLockEnabled = false;
        public static string DesiredModdedMode = "MODDED_DEFAULT";

        public static string TrackerBaseUrl = "";

        private static readonly string[] QuickJoinCodes = ["MODDED", "MOD", "MODS", "1", "123", "GTAG"];
        private int _quickJoinIndex = 0;

        private bool _pcPanelOpen = false;
        private string _customRoomCode = "MODDED";

        private int _trackedModdedPlayers = -1;
        private List<(string Code, int Players)> _topTrackedRooms = [];
        private float _lastTrackerPoll = -999f;
        private float _lastHeartbeat = -999f;

        private static readonly (string Name, string BaseMode)[] Modes =
        [
            ("Casual", "Casual"),
            ("Infection", "Infection"),
            ("Paintbrawl", "Paintbrawl"),
            ("FreezeTag", "FreezeTag")
        ];

        private bool IsModded
        {
            get
            {
                string m = CurrentMode ?? "";
                return m.StartsWith("MODDED_", StringComparison.OrdinalIgnoreCase);
            }
        }

        private string CurrentMode => ComputerUtils.Computer?.currentGameMode?.Value ?? "Infection";

        private string BaseModeName
        {
            get
            {
                string m = CurrentMode ?? "Infection";
                return m.StartsWith("MODDED_", StringComparison.OrdinalIgnoreCase) ? m.Substring(7) : m;
            }
        }

        internal void DrawPCOverlay()
        {
            if (GUI.Button(new Rect(10, 72, 130, 26), _pcPanelOpen ? "Modded Menu [-]" : "Modded Menu [+]"))
            {
                _pcPanelOpen = !_pcPanelOpen;
            }

            if (!_pcPanelOpen) return;

            GUI.Box(new Rect(10, 102, 260, 285), "GorillaComputer - Modded (PC)");

            float y = 128f;
            if (GUI.Button(new Rect(20, y, 240, 26), $"Modded Lobbies: {(IsModded ? "ON" : "OFF")}"))
            {
                ToggleModded();
            }
            y += 32f;

            GUI.Label(new Rect(20, y, 240, 22), $"Mode: {CurrentMode}");
            y += 22f;

            if (NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom)
            {
                bool inMod = NetworkSystem.Instance.GameModeString?.Contains("MODDED") ?? false;
                GUI.Label(new Rect(20, y, 240, 22), $"Room: {NetworkSystem.Instance.RoomName} ({NetworkSystem.Instance.RoomPlayerCount}p) {(inMod ? "[MODDED]" : "[NORMAL]")}");
            }
            else
            {
                GUI.Label(new Rect(20, y, 240, 22), "Room: Not in a room");
            }
            y += 26f;

            for (int i = 0; i < Modes.Length; i++)
            {
                float bx = 20f + (i % 2) * 122f;
                float by = y + (i / 2) * 28f;
                if (GUI.Button(new Rect(bx, by, 118, 24), Modes[i].Name))
                {
                    SetGameMode(Modes[i].BaseMode);
                }
            }
            y += 62f;

            _customRoomCode = GUI.TextField(new Rect(20, y, 150, 24), _customRoomCode, 10).ToUpper();
            if (GUI.Button(new Rect(175, y, 85, 24), "Join Code"))
            {
                if (!IsModded) ToggleModded();
                ComputerUtils.JoinRoom(_customRoomCode);
            }
            y += 30f;

            if (GUI.Button(new Rect(20, y, 118, 26), "Quick Modded"))
            {
                QuickJoinModdedRoom();
            }
            if (GUI.Button(new Rect(142, y, 118, 26), "Leave Room"))
            {
                ComputerUtils.LeaveRoom();
            }
        }

        private void Update()
        {
            if (string.IsNullOrEmpty(TrackerBaseUrl)) return;

            if (Time.realtimeSinceStartup > _lastTrackerPoll + 15f)
            {
                _lastTrackerPoll = Time.realtimeSinceStartup;
                StartCoroutine(PollTrackerStatus());
            }

            if (NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom &&
                (NetworkSystem.Instance.GameModeString?.Contains("MODDED") ?? false) &&
                Time.realtimeSinceStartup > _lastHeartbeat + 20f)
            {
                _lastHeartbeat = Time.realtimeSinceStartup;
                StartCoroutine(SendHeartbeat(NetworkSystem.Instance.RoomName, NetworkSystem.Instance.GameModeString, NetworkSystem.Instance.RoomPlayerCount));
            }
        }

        private IEnumerator SendHeartbeat(string room, string mode, int players)
        {
            string json = $"{{\"room\":\"{room}\",\"mode\":\"{mode}\",\"players\":{players}}}";
            using var req = new UnityWebRequest($"{TrackerBaseUrl.TrimEnd('/')}/heartbeat", "POST");
            byte[] body = Encoding.UTF8.GetBytes(json);
            req.uploadHandler = new UploadHandlerRaw(body);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            yield return req.SendWebRequest();
        }

        private IEnumerator PollTrackerStatus()
        {
            using var req = UnityWebRequest.Get($"{TrackerBaseUrl.TrimEnd('/')}/status");
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;

            string text = req.downloadHandler.text;
            var totalMatch = System.Text.RegularExpressions.Regex.Match(text, "\"totalModdedPlayers\"\\s*:\\s*(\\d+)");
            if (totalMatch.Success && int.TryParse(totalMatch.Groups[1].Value, out int total))
            {
                _trackedModdedPlayers = total;
            }

            var rooms = new List<(string, int)>();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, "\"code\"\\s*:\\s*\"([^\"]+)\"[^}]*\"players\"\\s*:\\s*(\\d+)"))
            {
                if (int.TryParse(m.Groups[2].Value, out int p))
                {
                    rooms.Add((m.Groups[1].Value, p));
                }
            }
            _topTrackedRooms = rooms;
            UpdateScreen();
        }

        private void ApplyGameMode(string targetMode)
        {
            if (ComputerUtils.Computer == null) return;

            if (!string.Equals(ComputerUtils.Queue, "DEFAULT", StringComparison.OrdinalIgnoreCase))
            {
                ComputerUtils.JoinQueue("DEFAULT", false);
            }

            ComputerUtils.Computer.currentGameMode.Value = targetMode;
            PlayerPrefs.SetString("currentGameMode", targetMode);

            try
            {
                var patchesType = typeof(GorillaLibrary.Constants).Assembly.GetType("GorillaLibrary.Patches.GorillaComputerPatches");
                string prefKey = patchesType?.GetProperty("ModePreferenceKey")?.GetValue(null) as string;
                if (!string.IsNullOrEmpty(prefKey))
                {
                    PlayerPrefs.SetString(prefKey, targetMode);
                }
            }
            catch { }

            PlayerPrefs.Save();
            ComputerUtils.Computer.OnModeSelectButtonPress(targetMode, ComputerUtils.Computer.leftHanded);
            try { GameModePages.SetSelectedGameModeShared(targetMode); } catch { }
            UpdateScreen();
        }

        private void SetGameMode(string baseMode)
        {
            string targetMode = IsModded ? $"MODDED_{baseMode}" : baseMode;
            ApplyGameMode(targetMode);
        }

        private void ToggleModded()
        {
            bool nextModded = !IsModded;
            ModdedLockEnabled = nextModded;
            string baseMode = BaseModeName;
            if (string.IsNullOrEmpty(baseMode)) baseMode = "Infection";
            string targetMode = nextModded ? $"MODDED_{baseMode}" : baseMode;
            ApplyGameMode(targetMode);
        }

        private void QuickJoinModdedRoom()
        {
            if (!IsModded) ToggleModded();

            string code = _topTrackedRooms.Count > 0
                ? _topTrackedRooms[_quickJoinIndex % _topTrackedRooms.Count].Code
                : QuickJoinCodes[_quickJoinIndex % QuickJoinCodes.Length];

            ComputerUtils.JoinRoom(code);
            UpdateScreen();
        }

        public override string GetContent()
        {
            StringBuilder str = new();

            str.AppendLine($"Modded Lobbies: {(IsModded ? "<color=green>ENABLED</color>" : "<color=red>DISABLED</color>")}");
            str.AppendLine($"Current Mode: {CurrentMode}");

            if (NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom)
            {
                string roomMode = NetworkSystem.Instance.GameModeString ?? "";
                bool isModdedRoom = roomMode.Contains("MODDED");
                str.AppendLine($"Room: {NetworkSystem.Instance.RoomName} ({NetworkSystem.Instance.RoomPlayerCount} players) - {(isModdedRoom ? "<color=green>MODDED</color>" : "<color=yellow>NORMAL</color>")}");
            }
            else
            {
                str.AppendLine("Room: Not in a room");
            }

            if (_trackedModdedPlayers >= 0)
            {
                str.AppendLine($"Modded Players Online: {_trackedModdedPlayers:n0}");
            }

            str.AppendLine();
            str.AppendLine("Select Lobby:");
            for (int i = 0; i < Modes.Length; i++)
            {
                bool selected = string.Equals(BaseModeName, Modes[i].BaseMode, StringComparison.OrdinalIgnoreCase);
                str.AppendLine($"  [{i + 1}] {(selected ? "> " : "")}{(IsModded ? "Modded " : "")}{Modes[i].Name}");
            }

            str.AppendLine();
            string nextCode = _topTrackedRooms.Count > 0
                ? $"{_topTrackedRooms[_quickJoinIndex % _topTrackedRooms.Count].Code} ({_topTrackedRooms[_quickJoinIndex % _topTrackedRooms.Count].Players}p)"
                : QuickJoinCodes[_quickJoinIndex % QuickJoinCodes.Length];
            str.AppendLine($"Quick-Join [OPT 2]: {nextCode}  ([OPT 3] Next)");

            return str.ToString();
        }

        public override void ProcessScreen(KeyBinding key)
        {
            switch (key)
            {
                case KeyBinding.enter:
                case KeyBinding.option1:
                    ToggleModded();
                    break;

                case KeyBinding.option2:
                    QuickJoinModdedRoom();
                    break;

                case KeyBinding.option3:
                    _quickJoinIndex++;
                    UpdateScreen();
                    break;

                case KeyBinding.one:
                    SetGameMode(Modes[0].BaseMode);
                    break;

                case KeyBinding.two:
                    SetGameMode(Modes[1].BaseMode);
                    break;

                case KeyBinding.three:
                    SetGameMode(Modes[2].BaseMode);
                    break;

                case KeyBinding.four:
                    SetGameMode(Modes[3].BaseMode);
                    break;
            }
        }
    }
}
