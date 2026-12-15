using GorillaComputer.Behaviours;
using GorillaComputer.Extension;
using GorillaComputer.Models;
using GorillaComputer.Utilities;
using GorillaNetworking;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GorillaComputer.Screens
{
    internal class RoomScreen : ComputerScreen
    {
        private enum RoomSubView
        {
            JoinCode,
            Favorites,
            Players
        }

        private const string FavoritesPrefKey = "MonkeOS_FavoriteRooms";
        private const int MaxFavorites = 9;

        private RoomSubView _subView = RoomSubView.JoinCode;
        private readonly List<string> _favorites = [];
        private string _statusNote = "";

        public override string Title => "Room";

        public override string Summary => _subView switch
        {
            RoomSubView.Favorites => "[1-9] Join Favorite | [OPT 3] Remove Last\n[OPT 2] Lobby Players",
            RoomSubView.Players => "[1-9] Toggle Mute Player\n[OPT 2] Join Room Code",
            _ => NetworkSystem.Instance.InRoom
                ? "[ENTER] Join | [OPT 1] Leave | [OPT 3] Save Fav\n[OPT 2] Favorites & Players"
                : "[ENTER] Join | [OPT 3] Save Favorite\n[OPT 2] Favorites & Players"
        };

        public void Awake()
        {
            LoadFavorites();

            NetworkSystem.Instance.OnMultiplayerStarted += UpdateScreen;
            NetworkSystem.Instance.OnReturnedToSinglePlayer += UpdateScreen;
            NetworkSystem.Instance.OnPlayerJoined += (_) => UpdateScreen();
            NetworkSystem.Instance.OnPlayerLeft += (_) => UpdateScreen();
            ComputerUtils.SetInVirtualStump += (_) => UpdateScreen();
        }

        private void LoadFavorites()
        {
            _favorites.Clear();
            string raw = PlayerPrefs.GetString(FavoritesPrefKey, "");
            if (string.IsNullOrEmpty(raw)) return;
            foreach (string part in raw.Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                string clean = part.Trim().ToUpperInvariant();
                if (!string.IsNullOrEmpty(clean) && !_favorites.Contains(clean))
                    _favorites.Add(clean);
            }
        }

        private void SaveFavorites()
        {
            PlayerPrefs.SetString(FavoritesPrefKey, string.Join("|", _favorites));
            PlayerPrefs.Save();
        }

        private static List<NetPlayer> GetOtherRoomPlayers()
        {
            var list = new List<NetPlayer>();
            if (!NetworkSystem.Instance.InRoom) return list;

            var all = NetworkSystem.Instance.AllNetPlayers;
            if (all == null) return list;

            var local = NetworkSystem.Instance.LocalPlayer;
            foreach (var p in all)
            {
                if (p == null || p == local || p.IsLocal) continue;
                list.Add(p);
                if (list.Count >= 9) break;
            }
            return list;
        }

        public override string GetContent()
        {
            StringBuilder str = new();

            if (_subView == RoomSubView.Favorites)
            {
                str.AppendLine($"<color=#ed6540>Favorite Room Codes ({_favorites.Count}/{MaxFavorites})</color>").AppendLine();
                if (!string.IsNullOrEmpty(_statusNote))
                {
                    str.AppendLine($"<color=#9be68a>{_statusNote}</color>").AppendLine();
                }

                if (_favorites.Count == 0)
                {
                    str.AppendLine("No saved favorites yet.");
                    str.AppendLine("Type a code on Join tab and press [OPT 3] to save.");
                }
                else
                {
                    for (int i = 0; i < _favorites.Count; i++)
                    {
                        str.AppendLine($"  [{i + 1}] {_favorites[i]}");
                    }
                }
                return str.ToString();
            }

            if (_subView == RoomSubView.Players)
            {
                if (!NetworkSystem.Instance.InRoom)
                {
                    str.AppendLine("<color=#ed6540>Lobby Players</color>").AppendLine();
                    str.AppendLine("Not currently in a room.");
                    return str.ToString();
                }

                var players = GetOtherRoomPlayers();
                str.AppendLine($"<color=#ed6540>Lobby Players ({NetworkSystem.Instance.RoomName})</color>").AppendLine();
                if (!string.IsNullOrEmpty(_statusNote))
                {
                    str.AppendLine($"<color=#9be68a>{_statusNote}</color>").AppendLine();
                }

                if (players.Count == 0)
                {
                    str.AppendLine("No other players in this room.");
                }
                else
                {
                    for (int i = 0; i < players.Count; i++)
                    {
                        var p = players[i];
                        bool muted = !string.IsNullOrEmpty(p.UserId) && PlayerPrefs.GetInt(p.UserId, 0) == 1;
                        string badge = muted ? " <color=#FF4444>[MUTED]</color>" : "";
                        str.AppendLine($"  [{i + 1}] {p.NickName}{badge}");
                    }
                }
                return str.ToString();
            }

            if (ComputerUtils.InParty)
            {
                str.AppendLine(ComputerUtils.IsPartyWithinCollider ? "Your group will travel with you." : "<color=#FF4444>You will leave your party unless you gather them here first!</color>").AppendLine();
            }

            str.AppendLine(NetworkSystem.Instance.InRoom ? $"Players In Room: {NetworkSystem.Instance.RoomPlayerCount} / {Photon.Pun.PhotonNetwork.CurrentRoom?.MaxPlayers ?? 10}" : $"Players Online: {NetworkSystem.Instance.GlobalPlayerCount():n0}").AppendLine();

            bool isSafeAccount = PlayFabAuthenticator.instance.GetSafety();

            if (!isSafeAccount)
            {
                var roomToJoin = ComputerUtils.Computer.roomToJoin;
                str.AppendLine($"Room Code: {roomToJoin}").AppendLine();

                if (ComputerUtils.Computer.roomFull)
                {
                    str.AppendLine("<color=#FF4444>Error: Room code is full!</color>");
                }

                if (ComputerUtils.Computer.roomNotAllowed)
                {
                    str.AppendLine("<color=#FF4444>Error: Room cannot be entered in this map!</color>");
                }
            }

            if (NetworkSystem.Instance.InRoom)
            {
                str.AppendLine($"Current Room: {NetworkSystem.Instance.RoomName}");
            }

            if (!string.IsNullOrEmpty(_statusNote))
            {
                str.AppendLine().AppendLine($"<color=#9be68a>{_statusNote}</color>");
            }

            return str.ToString();
        }

        private static bool TryGetDigitIndex(KeyBinding key, out int index)
        {
            if (key >= KeyBinding.one && key <= KeyBinding.nine)
            {
                index = (int)key - (int)KeyBinding.one;
                return true;
            }
            index = -1;
            return false;
        }

        private static void ToggleMutePlayer(NetPlayer player)
        {
            if (player == null || string.IsNullOrEmpty(player.UserId)) return;

            bool newMute = PlayerPrefs.GetInt(player.UserId, 0) != 1;
            PlayerPrefs.SetInt(player.UserId, newMute ? 1 : 0);
            PlayerPrefs.Save();

            try
            {
                foreach (var line in UnityEngine.Object.FindObjectsByType<GorillaPlayerScoreboardLine>(FindObjectsSortMode.None))
                {
                    if (line != null && line.linePlayer != null && line.linePlayer.UserId == player.UserId)
                    {
                        line.PressButton(newMute, GorillaPlayerLineButton.ButtonType.Mute);
                        line.UpdateLine();
                    }
                }
            }
            catch (Exception ex)
            {
                Tools.Logging.Warning($"Mute scoreboard sync failed: {ex.Message}");
            }
        }

        public override void ProcessScreen(KeyBinding key)
        {
            if (key == KeyBinding.option2)
            {
                _statusNote = "";
                _subView = (RoomSubView)(((int)_subView + 1) % 3);
                UpdateScreen();
                return;
            }

            if (_subView == RoomSubView.Favorites)
            {
                if (TryGetDigitIndex(key, out int favIdx) && favIdx < _favorites.Count)
                {
                    string code = _favorites[favIdx];
                    _statusNote = $"Joining {code}...";
                    ComputerUtils.JoinRoom(code);
                    UpdateScreen();
                    return;
                }

                if ((key == KeyBinding.option3 || key == KeyBinding.delete) && _favorites.Count > 0)
                {
                    string removed = _favorites[^1];
                    _favorites.RemoveAt(_favorites.Count - 1);
                    SaveFavorites();
                    _statusNote = $"Removed {removed}";
                    UpdateScreen();
                }
                return;
            }

            if (_subView == RoomSubView.Players)
            {
                if (TryGetDigitIndex(key, out int playerIdx))
                {
                    var players = GetOtherRoomPlayers();
                    if (playerIdx < players.Count)
                    {
                        var target = players[playerIdx];
                        ToggleMutePlayer(target);
                        bool isMuted = PlayerPrefs.GetInt(target.UserId, 0) == 1;
                        _statusNote = $"{(isMuted ? "Muted" : "Unmuted")} {target.NickName}";
                        UpdateScreen();
                    }
                }
                return;
            }

            var roomToJoin = ComputerUtils.Computer.roomToJoin;

            switch (key)
            {
                case KeyBinding.delete:
                    _statusNote = "";
                    if ((ComputerUtils.PlayerInVirtualStump && roomToJoin.Length > 1) || (!ComputerUtils.PlayerInVirtualStump && roomToJoin.Length > 0))
                    {
                        roomToJoin = roomToJoin[..^1];
                    }
                    ComputerUtils.Computer.roomToJoin = roomToJoin;
                    UpdateScreen();
                    break;

                case KeyBinding.enter:
                    if ((ComputerUtils.PlayerInVirtualStump && roomToJoin.Length <= 1) || (!ComputerUtils.PlayerInVirtualStump && roomToJoin.Length == 0)) return;
                    ComputerUtils.JoinRoom(roomToJoin);
                    break;

                case KeyBinding.option1:
                    if (!NetworkSystem.Instance.InRoom) return;
                    ComputerUtils.LeaveRoom();
                    break;

                case KeyBinding.option3:
                    string codeToSave = !string.IsNullOrWhiteSpace(roomToJoin)
                        ? roomToJoin.Trim().ToUpperInvariant()
                        : (NetworkSystem.Instance.InRoom ? NetworkSystem.Instance.RoomName?.Trim().ToUpperInvariant() : "");

                    if (string.IsNullOrEmpty(codeToSave))
                    {
                        _statusNote = "Type a code or join a room first!";
                    }
                    else if (_favorites.Contains(codeToSave))
                    {
                        _statusNote = $"'{codeToSave}' is already in favorites.";
                    }
                    else
                    {
                        if (_favorites.Count >= MaxFavorites)
                            _favorites.RemoveAt(0);
                        _favorites.Add(codeToSave);
                        SaveFavorites();
                        _statusNote = $"Saved '{codeToSave}' to favorites!";
                    }
                    UpdateScreen();
                    break;

                default:
                    if (key.IsFunctionKey() || roomToJoin.Length >= 10) return;
                    _statusNote = "";
                    roomToJoin += key.GetKeyString();
                    ComputerUtils.Computer.roomToJoin = roomToJoin;
                    UpdateScreen();
                    break;
            }
        }
    }
}
