using BepInEx;
using BepInEx.Logging;
using GorillaComputer.Behaviours;
using HarmonyLib;
using UnityEngine;
using WhoIsTalking;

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

            gameObject.AddComponent<WhoIsTalkingManager>();

            GorillaTagger.OnPlayerSpawned(() => new GameObject(typeof(Main).FullName).AddComponent<Main>());
            Harmony.CreateAndPatchAll(GetType().Assembly, Constants.GUID);

            Logger.LogInfo($"{Constants.Name} v{Constants.Version} loaded!");
        }
    }
}
