using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using System.Text;

namespace GorillaComputer.Screens
{
    internal class ThemeScreen : ComputerScreen
    {
        public override string Title => "Theme";
        public override string Summary => "[1] Classic CI | [2] MonkeOS\n[ENTER / OPT 1] Toggle Theme";

        public override string GetContent()
        {
            bool isClassic = Singleton<Main>.Instance != null && Singleton<Main>.Instance.IsClassicMode;
            StringBuilder sb = new();

            sb.AppendLine($"Active Theme: <color=#9be68a>{(isClassic ? "Classic CI" : "MonkeOS")}</color>");
            sb.AppendLine();
            sb.AppendLine($"  [1] Classic CI {(isClassic ? "<color=#9be68a>[ACTIVE]</color>" : "")}");
            sb.AppendLine("      Toni Macaroni CI monitor & classic menu");
            sb.AppendLine();
            sb.AppendLine($"  [2] MonkeOS {(!isClassic ? "<color=#9be68a>[ACTIVE]</color>" : "")}");
            sb.AppendLine("      Modern flat monitor, wallpaper & sidebar");
            sb.AppendLine();
            sb.AppendLine("Theme choice is saved automatically.");

            return sb.ToString();
        }

        public override void ProcessScreen(KeyBinding key)
        {
            var main = Singleton<Main>.Instance;
            if (main == null) return;

            switch (key)
            {
                case KeyBinding.one:
                    if (!main.IsClassicMode)
                        main.SetClassicMode(true);
                    UpdateScreen();
                    break;

                case KeyBinding.two:
                    if (main.IsClassicMode)
                        main.SetClassicMode(false);
                    UpdateScreen();
                    break;

                case KeyBinding.enter:
                case KeyBinding.option1:
                    main.SetClassicMode(!main.IsClassicMode);
                    UpdateScreen();
                    break;
            }
        }
    }
}
