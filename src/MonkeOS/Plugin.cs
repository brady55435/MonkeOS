using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using ComputerInterface;
using ComputerInterface.Loader;
using HarmonyLib;
using WhoIsTalking;

namespace GorillaComputer
{
    [BepInPlugin(Constants.GUID, Constants.Name, Constants.Version)]
    [BepInDependency("dev.gorillalibrary", BepInDependency.DependencyFlags.SoftDependency)]
    internal class Plugin : BaseUnityPlugin, IModLoader
    {
        public static ManualLogSource TiedLogger;

        public string LoaderName => "BepInEx";
        public string ModVersion => Info.Metadata.Version.ToString();
        public Harmony Harmony { get; set; }
        public Action<object> OnLogMessage => Logger.LogMessage;
        public Action<object> OnLogWarning => Logger.LogWarning;
        public Action<object> OnLogError => Logger.LogError;
        public new ConfigFile Config => base.Config;

        public void InitializeHarmony() => Harmony = Harmony.CreateAndPatchAll(GetType().Assembly, Constants.GUID);

        public void Awake()
        {
            TiedLogger = Logger;
            gameObject.AddComponent<WhoIsTalkingManager>();
            PluginCore.InitializeModLoader(this);
            Logger.LogInfo($"{Constants.Name} v{Constants.Version} loaded!");
        }
    }
}
