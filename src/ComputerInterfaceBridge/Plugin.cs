using System;
using System.Reflection;
using BepInEx;

namespace ComputerInterface
{
    [BepInPlugin("tonimacaroni.computerinterface", "ComputerInterface", "1.6.1")]
    public class Plugin : BaseUnityPlugin
    {
        private void Awake()
        {
            AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
            {
                var requested = new AssemblyName(args.Name);
                if (string.Equals(requested.Name, "ComputerInterface.BepInEx", StringComparison.OrdinalIgnoreCase))
                    return typeof(Plugin).Assembly;

                return null;
            };

            Logger.LogInfo("ComputerInterface bridge (MonkeOS) loaded.");
        }
    }
}
//imported this to help me
