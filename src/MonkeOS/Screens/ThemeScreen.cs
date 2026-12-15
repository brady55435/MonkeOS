using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using System.Text;

namespace GorillaComputer.Screens
{
    internal class ThemeScreen : ComputerScreen
    {
        public override string Title => "Theme";
        public override string Summary => "[1] Classic CI | [2] MonkeOS | [3] Color | [4] Keys\n[5] Wallpaper | [6] Reload | [7] Auto-Lock";

        public override string GetContent()
        {
            var main = Singleton<Main>.Instance;
            bool isClassic = main != null && main.IsClassicMode;
            StringBuilder sb = new();

            sb.AppendLine($"Active Theme: <color=#9be68a>{(isClassic ? "Classic CI" : "MonkeOS")}</color>");
            sb.AppendLine($"  [1] Classic CI {(isClassic ? "<color=#9be68a>[ACTIVE]</color>" : "")}");
            sb.AppendLine($"  [2] MonkeOS {(!isClassic ? "<color=#9be68a>[ACTIVE]</color>" : "")}");
            sb.AppendLine();

            if (main != null)
            {
                string lockState = main.AutoLockEnabled ? "<color=#9be68a>[ON]</color>" : "<color=#FF4444>[OFF]</color>";
                sb.AppendLine($"  [3] Screen Color: <color=#66CCFF>{main.CurrentScreenColorName}</color>");
                sb.AppendLine($"  [4] Key Colors:   <color=#66CCFF>{main.CurrentKeyThemeName}</color>");
                sb.AppendLine($"  [5] Wallpaper:    <color=#66CCFF>{main.CurrentWallpaperName}</color> ({main.CustomWallpaperCount} custom)");
                sb.AppendLine("  [6] Reload Wallpapers/ folder");
                sb.AppendLine($"  [7] Auto-Lock (60s): {lockState}");
            }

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

                case KeyBinding.three:
                    main.CycleScreenColor();
                    UpdateScreen();
                    break;

                case KeyBinding.four:
                    main.CycleKeyTheme();
                    UpdateScreen();
                    break;

                case KeyBinding.five:
                    main.CycleWallpaper();
                    UpdateScreen();
                    break;

                case KeyBinding.six:
                    main.ReloadWallpapers(true);
                    UpdateScreen();
                    break;

                case KeyBinding.seven:
                    main.ToggleAutoLock();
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
