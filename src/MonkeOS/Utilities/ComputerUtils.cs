using GorillaComputer.Extension;
using GorillaComputer.Tools;
using GorillaTagScripts;
using GorillaTagScripts.VirtualStumpCustomMaps;
using HarmonyLib;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace GorillaComputer.Utilities
{
    public static class ComputerUtils
    {
        public static GorillaNetworking.GorillaComputer Computer => GorillaNetworking.GorillaComputer.instance;

        public static GorillaFriendCollider FriendCollider => Computer.friendJoinCollider;

        public static bool InParty => FriendshipGroupDetection.Instance.IsInParty;

        public static bool IsPartyWithinCollider => FriendshipGroupDetection.Instance.IsPartyWithinCollider(FriendCollider);

        public static bool InVirtualStump => Computer.IsPlayerInVirtualStump();

        public static bool IsNamePermitted(string name) => Computer.CheckAutoBanListForName(name);

        public static bool PlayerInVirtualStump => Computer.IsPlayerInVirtualStump();


        public static event Action<bool> SetInVirtualStump;

        public static void SetInVStump(bool inVStump) => SetInVirtualStump?.SafeInvoke(inVStump);


        public static void JoinRoom(string roomCode)
        {
            if ((!InVirtualStump && roomCode == "") || (InVirtualStump && roomCode.Length == 1) || roomCode.Length > 10 || !IsNamePermitted(roomCode)) return;

            if (InParty && !IsPartyWithinCollider)
            {
                FriendshipGroupDetection.Instance.LeaveParty();
            }

            if (InVirtualStump)
            {
                AccessTools.Method(typeof(CustomMapManager), "UnloadMap")?.Invoke(null, [false]);
            }

            GorillaNetworking.PhotonNetworkController.Instance.AttemptToJoinSpecificRoom(roomCode, InParty ? GorillaNetworking.JoinType.JoinWithParty : GorillaNetworking.JoinType.Solo);
        }

        public static async void LeaveRoom()
        {
            if (!NetworkSystem.Instance.InRoom) return;

            if (FriendshipGroupDetection.Instance.IsInParty)
            {
                FriendshipGroupDetection.Instance.LeaveParty();
                await Task.Delay(1000);
            }

            await NetworkSystem.Instance.ReturnToSinglePlayer();
        }

        public static void InitializeMaterial(Color colour)
        {
            if (NetworkSystem.Instance.InRoom)
            {
                GorillaTagger.Instance.myVRRig.SendRPC("RPC_InitializeNoobMaterial", RpcTarget.All, colour.r, colour.g, colour.b);
            }
        }

        public static string Name
        {
            get
            {
                return NetworkSystem.Instance.GetMyNickName();
            }
            set
            {
                if (value == "" || value.Length > 12 || !IsNamePermitted(value)) return;

                NetworkSystem.Instance.SetMyNickName(value);
                CustomMapsTerminal.RequestDriverNickNameRefresh();

                AccessTools.Method(Computer.GetType(), "SetNameTagText").Invoke(Computer, [value]);

                Computer.savedName = value;
                Computer.currentName = value;

                PlayerPrefs.SetString("playerName", value);
                PlayerPrefs.Save();

                InitializeMaterial(Colour);
            }
        }

        public static bool Nametags
        {
            get
            {
                return Computer.NametagsEnabled;
            }
            set
            {
                Computer.GetMethod("UpdateNametagSetting").Invoke(Computer, [value]);
            }
        }

        public static Color Color
        {
            get => Colour;
            set => Colour = value;
        }

        public static Color Colour
        {
            get
            {
                float r = Mathf.Clamp01(PlayerPrefs.GetFloat("redValue", 0f));
                float g = Mathf.Clamp01(PlayerPrefs.GetFloat("greenValue", 0f));
                float b = Mathf.Clamp01(PlayerPrefs.GetFloat("blueValue", 0f));

                return new Color(r, g, b);
            }
            set
            {
                (float r, float g, float b) = (value.r, value.g, value.b);

                PlayerPrefs.SetFloat("redValue", Mathf.Clamp01(r));
                PlayerPrefs.SetFloat("greenValue", Mathf.Clamp01(g));
                PlayerPrefs.SetFloat("blueValue", Mathf.Clamp01(b));
                PlayerPrefs.Save();

                GorillaTagger.Instance.UpdateColor(r, g, b);

                InitializeMaterial(value);
            }
        }

        public enum TurnMode
        {
            Snap,
            Smooth,
            None
        }

        public static TurnMode TurnType
        {
            get
            {
                return PlayerPrefs.GetString("stickTurning", "SNAP") switch
                {
                    "SNAP" => TurnMode.Snap,
                    "SMOOTH" => TurnMode.Smooth,
                    "NONE" => TurnMode.None,
                    _ => throw new ArgumentOutOfRangeException()
                };
            }
            set
            {
                string stickTurning = value.ToString().ToUpper();

                PlayerPrefs.SetString("stickTurning", stickTurning);
                PlayerPrefs.Save();

                AccessTools.Field(Computer.GetType(), "turnType").SetValue(Computer, stickTurning);

                GorillaTagger.Instance.GetComponent<GorillaSnapTurn>().ChangeTurnMode(stickTurning, (int)AccessTools.Field(Computer.GetType(), "turnValue").GetValue(Computer));
            }
        }

        public static int TurnValue
        {
            get
            {
                return PlayerPrefs.GetInt("turnFactor", 4);
            }
            set
            {
                PlayerPrefs.SetInt("turnFactor", value);
                PlayerPrefs.Save();

                (var turnType, var turnValue) = (AccessTools.Field(Computer.GetType(), "turnType"), AccessTools.Field(Computer.GetType(), "turnValue"));

                GorillaTagger.Instance.GetComponent<GorillaSnapTurn>().ChangeTurnMode((string)turnType.GetValue(Computer), value);

                turnValue.SetValue(Computer, value);
            }
        }

        public enum PTTMode
        {
            AllChat,
            PushToTalk,
            PushToMute
        }

        public static PTTMode PushToTalkType
        {
            get
            {
                return Computer.pttType switch
                {
                    "ALL CHAT" => PTTMode.AllChat,
                    "PUSH TO TALK" => PTTMode.PushToTalk,
                    "PUSH TO MUTE" => PTTMode.PushToMute,
                    _ => PTTMode.AllChat
                };
            }
            set
            {
                Computer.pttType = value switch
                {
                    PTTMode.AllChat => "ALL CHAT",
                    PTTMode.PushToTalk => "PUSH TO TALK",
                    PTTMode.PushToMute => "PUSH TO MUTE",
                    _ => "ADD CHAT"
                };
            }
        }

        public static string Queue
        {
            get
            {
                return Computer.currentQueue;
            }
            set
            {
                Computer.currentQueue = value;
                PlayerPrefs.SetString("currentQueue", Computer.currentQueue);
            }
        }

        public static int TroopPopulation
        {
            get
            {
                return (int)Computer.GetField("currentTroopPopulation").GetValue(Computer);
            }
            set
            {
                Computer.GetField("currentTroopPopulation").SetValue(Computer, value);
            }
        }

        public static bool TroopQueueActive
        {
            get
            {
                return Computer.troopQueueActive;
            }
            set
            {
                Computer.troopQueueActive = value;
                PlayerPrefs.SetInt("troopQueueActive", value ? 1 : 0);
            }
        }

        public static string TroopName
        {
            get
            {
                return Computer.troopName;
            }
            set
            {
                Computer.troopName = value;
                PlayerPrefs.SetString("troopName", Computer.troopName);
            }
        }

        public static List<string> TopTroops
        {
            get
            {
                var list = (List<string>)Computer.GetField("topTroops").GetValue(Computer);
                return list.Skip(1).ToList();
            }
        }

        public static bool InTroop => TroopName != "";

        public static void JoinQueue(string queueName, bool isTroopQueue = false)
        {
            Queue = queueName;
            TroopQueueActive = isTroopQueue;
            TroopPopulation = -1;
        }

        public static bool IsValidTroopName(string troop) => !string.IsNullOrEmpty(troop) && troop.Length <= 12 && (IsCompetitiveAllowed || troop != "COMPETITIVE") && IsNamePermitted(troop);

        public static void JoinTroop(string troop)
        {
            if (!IsValidTroopName(troop))
            {
                Logging.Warning($"Troop name '{troop}' is not valid");
                return;
            }

            TroopPopulation = -1;
            TroopName = troop;
            RequestTroopPopulation();
            if (TroopQueueActive) Queue = troop;

            PlayerPrefs.Save();

            JoinTroopQueue();
        }

        public static void LeaveTroop()
        {
            if (IsValidTroopName(TroopName))
            {
                Computer.troopToJoin = TroopName;
            }

            TroopPopulation = -1;
            TroopName = "";
            JoinQueue("DEFAULT", false);
        }

        public static void JoinTroopQueue()
        {
            if (!IsValidTroopName(TroopName))
            {
                Logging.Warning($"Troop name '{TroopName}' is not valid");
                return;
            }

            TroopPopulation = -1;
            JoinQueue(TroopName, true);
            RequestTroopPopulation();
        }

        public static void RequestTroopPopulation(bool forceUpdate = true)
        {
            Computer.GetField("troopPopulationCheckCooldown").SetValue(Computer, 1f);
            Computer.GetMethod("RequestTroopPopulation").Invoke(Computer, [forceUpdate]);
        }

        public static bool IsCompetitiveAllowed => Computer.allowedInCompetitive;

        public static string[] AllowedMaps
        {
            get
            {
                var maps = Computer.allowedMapsToJoin;
                if (maps.Length > 5) return maps.Take(5).ToArray();
                return maps;
            }
        }

        public static string GroupMap => AllowedMaps.Length > 1 ? Computer.groupMapJoin : AllowedMaps.First().ToUpper();

        public static void SetGroupMap(string map, int index)
        {
            Computer.groupMapJoin = map;
            Computer.groupMapJoinIndex = index;

            PlayerPrefs.SetString("groupMapJoin", Computer.groupMapJoin);
            PlayerPrefs.SetInt("groupMapJoinIndex", Computer.groupMapJoinIndex);
            PlayerPrefs.Save();
        }

        public static void JoinGroupMap() => Computer.OnGroupJoinButtonPress(Mathf.Min(AllowedMaps.Length - 1, Computer.groupMapJoinIndex), FriendCollider);

        public static void RefreshRigVoices() => RigContainer.RefreshAllRigVoices();

        public static bool UseVoiceChat
        {
            get
            {
                return Computer.voiceChatOn == "TRUE";
            }
            set
            {
                string useVc = value ? "TRUE" : "FALSE";

                Computer.voiceChatOn = useVc;

                PlayerPrefs.SetString("voiceChatOn", useVc);
                PlayerPrefs.Save();

                RefreshRigVoices();
            }
        }

        public static bool ItemParticles
        {
            get
            {
                return !Computer.disableParticles;
            }
            set
            {
                Computer.disableParticles = !value;

                PlayerPrefs.SetString("disableParticles", Computer.disableParticles ? "TRUE" : "FALSE");
                PlayerPrefs.Save();

                GorillaTagger.Instance.ShowCosmeticParticles(value);
            }
        }

        public static float InstrumentVolume
        {
            get
            {
                return Computer.instrumentVolume;
            }
            set
            {
                Computer.instrumentVolume = value;

                PlayerPrefs.SetFloat("instrumentVolume", value);
                PlayerPrefs.Save();
            }
        }

        public enum AutomodMode
        {
            Off,
            Moderate,
            Aggressive
        }

        public static AutomodMode AutoMute
        {
            get
            {
                return (AutomodMode)PlayerPrefs.GetInt("autoMute", 1);
            }
            set
            {
                Computer.autoMuteType = value.ToString().ToUpper();

                PlayerPrefs.SetInt("autoMute", (int)value);
                PlayerPrefs.Save();

                RefreshRigVoices();
            }
        }

        public static GorillaNetworking.CreditsView CreditsView => Computer.creditsView;

        public static int CreditPageCount
        {
            get
            {
                return (int)CreditsView.GetProperty("TotalPages").GetValue(CreditsView);
            }
        }

        public static int CreditCurrentPage
        {
            get
            {
                return (int)CreditsView.GetField("currentPage").GetValue(CreditsView);
            }
            set
            {
                CreditsView.GetField("currentPage").SetValue(CreditsView, value < 0 ? CreditPageCount + value : value % CreditPageCount);
            }
        }

        public static (string Title, List<string> Entries, bool Continue) CreditGetPage(int page)
        {
            object pageEntries = CreditsView.GetMethod("GetPageEntries").Invoke(CreditsView, [page]);

            object currentSection = pageEntries.GetField("Item1").GetValue(pageEntries);

            int currentSubPage = (int)pageEntries.GetField("Item2").GetValue(pageEntries);

            string title = (string)currentSection.GetProperty("Title").GetValue(currentSection);

            IEnumerable<string> entries = (IEnumerable<string>)CreditsView.GetMethod("PageOfSection").Invoke(CreditsView, [currentSection, currentSubPage]);

            return (title, entries.ToList(), currentSubPage > 0);
        }

        public static Dictionary<string, string> SupportData
        {
            get
            {
                return new Dictionary<string, string>()
                {
                    {
                        "Player ID",
                        GorillaNetworking.PlayFabAuthenticator.instance.GetPlayFabPlayerId()
                    },
                    {
                        "Platform",
                        $"{(PlatformTagJoin)AccessTools.Field(typeof(GorillaNetworking.PlayFabAuthenticator), "platform").GetValue(GorillaNetworking.PlayFabAuthenticator.instance)} (Modded)"
                    },
                    {
                        "Build Version",
                        Computer.version
                    },
                    {
                        "Build Date",
                        Computer.buildDate
                    }
                };
            }
        }
    }
}
