using BepInEx;
using BepInEx.Logging;
using GorillaComputer.Behaviours;
using HarmonyLib;
using UnityEngine;
using WhoIsTalking;
// HI thanks for checking out my project!!
namespace GorillaComputer
{
    [BepInPlugin(Constants.GUID, Constants.Name, Constants.Version)]
    [BepInDependency("dev.gorillalibrary", BepInDependency.DependencyFlags.SoftDependency)]
    internal class Plugin : BaseUnityPlugin
    {
        public static ManualLogSource TiedLogger;

        public void Awake()
        {
            TiedLogger = Logger;

            GorillaTagger.OnPlayerSpawned(() =>
            {
                new GameObject(typeof(Main).FullName).AddComponent<Main>();
                var tagMgr = new GameObject("MonkeOS_WhoIsTalking");
                DontDestroyOnLoad(tagMgr);
                tagMgr.AddComponent<WhoIsTalkingManager>();
            });
            Harmony.CreateAndPatchAll(GetType().Assembly, Constants.GUID);

            Logger.LogInfo($"{Constants.Name} v{Constants.Version} loaded!");
        }
    }
}
