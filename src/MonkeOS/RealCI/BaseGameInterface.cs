using System;
using System.Threading.Tasks;
using GorillaComputer.Utilities;
using GorillaNetworking;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
// missed old gtag so I found the old ci
namespace GorillaComputer.RealCI
{
    public static class BaseGameInterface
    {
        public enum ETurnMode
        {
            Snap,
            Smooth,
            None
        }

        public enum EPTTMode
        {
            AllChat,
            PushToTalk,
            PushToMute
        }

        public static string GetName() => ComputerUtils.Name;

        public static bool SetName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 12 || !ComputerUtils.IsNamePermitted(name))
                return false;
            ComputerUtils.Name = name;
            return true;
        }

        public static Color GetColor() => ComputerUtils.Colour;

        public static void SetColor(float r, float g, float b)
        {
            ComputerUtils.Colour = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b));
        }

        public static ETurnMode GetTurnMode()
        {
            return ComputerUtils.TurnType switch
            {
                ComputerUtils.TurnMode.Snap => ETurnMode.Snap,
                ComputerUtils.TurnMode.Smooth => ETurnMode.Smooth,
                _ => ETurnMode.None
            };
        }

        public static void SetTurnMode(ETurnMode mode)
        {
            ComputerUtils.TurnType = mode switch
            {
                ETurnMode.Snap => ComputerUtils.TurnMode.Snap,
                ETurnMode.Smooth => ComputerUtils.TurnMode.Smooth,
                _ => ComputerUtils.TurnMode.None
            };
        }

        public static int GetTurnValue() => ComputerUtils.TurnValue;

        public static void SetTurnValue(int val)
        {
            ComputerUtils.TurnValue = Mathf.Clamp(val, 1, 9);
        }

        public static EPTTMode GetPttMode()
        {
            return ComputerUtils.PushToTalkType switch
            {
                ComputerUtils.PTTMode.PushToTalk => EPTTMode.PushToTalk,
                ComputerUtils.PTTMode.PushToMute => EPTTMode.PushToMute,
                _ => EPTTMode.AllChat
            };
        }

        public static void SetPttMode(EPTTMode mode)
        {
            ComputerUtils.PushToTalkType = mode switch
            {
                EPTTMode.PushToTalk => ComputerUtils.PTTMode.PushToTalk,
                EPTTMode.PushToMute => ComputerUtils.PTTMode.PushToMute,
                _ => ComputerUtils.PTTMode.AllChat
            };
        }

        public static bool GetVoiceMode()
        {
            return ComputerUtils.Computer != null && ComputerUtils.Computer.voiceChatOn == "TRUE";
        }

        public static void SetVoiceMode(bool voiceOn)
        {
            if (ComputerUtils.Computer == null) return;
            string val = voiceOn ? "TRUE" : "FALSE";
            ComputerUtils.Computer.voiceChatOn = val;
            PlayerPrefs.SetString("voiceChatOn", val);
            PlayerPrefs.Save();
        }

        public static bool GetItemMode()
        {
            return ComputerUtils.Computer != null && !ComputerUtils.Computer.disableParticles;
        }

        public static void SetItemMode(bool particlesOn)
        {
            if (ComputerUtils.Computer == null) return;
            ComputerUtils.Computer.disableParticles = !particlesOn;
            PlayerPrefs.SetString("disableParticles", particlesOn ? "FALSE" : "TRUE");
            PlayerPrefs.Save();
        }

        public static string GetQueue() => ComputerUtils.Queue ?? "DEFAULT";

        public static void SetQueue(string queue)
        {
            if (string.IsNullOrEmpty(queue)) return;
            ComputerUtils.Queue = queue;
            PlayerPrefs.Save();
        }

        public static void JoinRoom(string roomId)
        {
            if (string.IsNullOrWhiteSpace(roomId)) return;
            ComputerUtils.JoinRoom(roomId.Trim().ToUpperInvariant());
        }

        public static Task Disconnect()
        {
            ComputerUtils.LeaveRoom();
            return Task.CompletedTask;
        }

        public static void JoinGroupMap(int mapIdx)
        {
            if (ComputerUtils.Computer == null) return;
            ComputerUtils.Computer.groupMapJoinIndex = mapIdx;
            AccessTools.Method(typeof(GorillaNetworking.GorillaComputer), "OnGroupJoinButtonPress")
                ?.Invoke(ComputerUtils.Computer, new object[] { mapIdx, null });
        }

        public static string GetRoomCode()
        {
            return NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom
                ? NetworkSystem.Instance.RoomName
                : null;
        }

        public static int GetPlayersInRoom()
        {
            return PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null
                ? PhotonNetwork.CurrentRoom.PlayerCount
                : 0;
        }

        public static int GetGlobalPlayersOnline()
        {
            try
            {
                NetworkRegionInfo[] regionData = (NetworkRegionInfo[])AccessTools
                    .Field(typeof(NetworkSystemPUN), "regionData")
                    ?.GetValue(NetworkSystem.Instance);
                if (regionData == null) return 0;
                int sum = 0;
                foreach (var rd in regionData) sum += rd.playersInRegion;
                return sum;
            }
            catch
            {
                return 0;
            }
        }
    }
}
