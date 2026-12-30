using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using System.Text;

namespace GorillaComputer.Screens
{
    internal class ThemeScreen : ComputerScreen
    {
        public override string Title => "Theme";
        public override string Summary => "[1] Legacy CI | [2] MonkeOS | [3] CI | [4] Color\n[5] Keys | [6] Wallpaper | [7] Reload | [8] Auto-Lock";

        public override string GetContent()
        {
            var main = Singleton<Main>.Instance;
            var theme = main != null ? main.CurrentTheme : Main.MonitorTheme.MonkeOS;
            string activeName = theme switch
            {
                Main.MonitorTheme.ClassicCI => "Legacy CI",
                Main.MonitorTheme.RealCI => "CI",
                _ => "MonkeOS"
            };
            StringBuilder sb = new();

            sb.AppendLine($"Active Theme: <color=#9be68a>{activeName}</color>");
            sb.AppendLine($"  [1] Legacy CI {(theme == Main.MonitorTheme.ClassicCI ? "<color=#9be68a>[ACTIVE]</color>" : "")}");
            sb.AppendLine($"  [2] MonkeOS   {(theme == Main.MonitorTheme.MonkeOS ? "<color=#9be68a>[ACTIVE]</color>" : "")}");
            sb.AppendLine($"  [3] CI        {(theme == Main.MonitorTheme.RealCI ? "<color=#9be68a>[ACTIVE]</color>" : "")}");
            sb.AppendLine();

            if (main != null)
            {
                string lockState = main.AutoLockEnabled ? "<color=#9be68a>[ON]</color>" : "<color=#FF4444>[OFF]</color>";
                sb.AppendLine($"  [4] Screen Color: <color=#66CCFF>{main.CurrentScreenColorName}</color>");
                sb.AppendLine($"  [5] Key Colors:   <color=#66CCFF>{main.CurrentKeyThemeName}</color>");
                sb.AppendLine($"  [6] Wallpaper:    <color=#66CCFF>{main.CurrentWallpaperName}</color> ({main.CustomWallpaperCount} custom)");
                sb.AppendLine("  [7] Reload Wallpapers/ folder");
                sb.AppendLine($"  [8] Auto-Lock (60s): {lockState}");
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
                    main.SetTheme(Main.MonitorTheme.ClassicCI);
                    UpdateScreen();
                    break;

                case KeyBinding.two:
                    main.SetTheme(Main.MonitorTheme.MonkeOS);
                    UpdateScreen();
                    break;

                case KeyBinding.three:
                    main.SetTheme(Main.MonitorTheme.RealCI);
                    UpdateScreen();
                    break;

                case KeyBinding.four:
                    main.CycleScreenColor();
                    UpdateScreen();
                    break;

                case KeyBinding.five:
                    main.CycleKeyTheme();
                    UpdateScreen();
                    break;

                case KeyBinding.six:
                    main.CycleWallpaper();
                    UpdateScreen();
                    break;

                case KeyBinding.seven:
                    main.ReloadWallpapers(true);
                    UpdateScreen();
                    break;

                case KeyBinding.eight:
                    main.ToggleAutoLock();
                    UpdateScreen();
                    break;

                case KeyBinding.enter:
                case KeyBinding.option1:
                    var next = (Main.MonitorTheme)(((int)main.CurrentTheme + 1) % 3);
                    main.SetTheme(next);
                    UpdateScreen();
                    break;
            }
        }
    }
}
