using BepInEx;

namespace ComputerInterface
{
    [BepInPlugin("tonimacaroni.computerinterface", "ComputerInterface", "1.6.1")]
    public class Plugin : BaseUnityPlugin
    {
        private void Awake()
        {
            Logger.LogInfo("ComputerInterface bridge (MonkeOS) loaded.");
        }
    }
}
