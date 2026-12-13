using BepInEx;
using BepInEx.Logging;
using GorillaComputer.Behaviours;
using HarmonyLib;
using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using WhoIsTalking;

namespace GorillaComputer
{
    [BepInPlugin(Constants.GUID, Constants.Name, Constants.Version)]
    [BepInDependency("dev.gorillalibrary", BepInDependency.DependencyFlags.SoftDependency)]
    internal class Plugin : BaseUnityPlugin
    {
        public static ManualLogSource TiedLogger;
        private static Assembly _embeddedCosmeticsAsm;

        public void Awake()
        {
            TiedLogger = Logger;

            LoadEmbeddedCosmeticsDescriptors();

            gameObject.AddComponent<WhoIsTalkingManager>();

            GorillaTagger.OnPlayerSpawned(() => new GameObject(typeof(Main).FullName).AddComponent<Main>());
            Harmony.CreateAndPatchAll(GetType().Assembly, Constants.GUID);

            Logger.LogInfo($"{Constants.Name} v{Constants.Version} loaded!");
        }

        private void LoadEmbeddedCosmeticsDescriptors()
        {
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (string.Equals(asm.GetName().Name, "CustomCosmetics", StringComparison.OrdinalIgnoreCase))
                    {
                        _embeddedCosmeticsAsm = asm;
                        return;
                    }
                }

                using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MonkeOS.Embedded.CustomCosmetics.dll");
                if (stream == null) return;

                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                _embeddedCosmeticsAsm = Assembly.Load(ms.ToArray());

                AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
                {
                    if (new AssemblyName(args.Name).Name.Equals("CustomCosmetics", StringComparison.OrdinalIgnoreCase))
                        return _embeddedCosmeticsAsm;
                    return null;
                };

                Logger.LogInfo("[MonkeOS] Loaded embedded CustomCosmetics descriptor assembly.");
            }
            catch (Exception ex)
            {
                Logger.LogWarning($"[MonkeOS] Could not load embedded CustomCosmetics descriptors: {ex.Message}");
            }
        }
    }
}
