using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using System.Text;
using WhoIsTalking;

namespace GorillaComputer.Screens
{
    internal class NametagsScreen : ComputerScreen
    {
        public override string Title => "Nametags";
        public override string Summary => "[1] Tags | [2] Voice | [3] Platform\n[4] Size | [5] Hz | [6] Modder Red";

        public override string GetContent()
        {
            StringBuilder sb = new();

            string ToggleStr(bool on) => on ? "<color=#9be68a>[ON]</color>" : "<color=#FF4444>[OFF]</color>";

            sb.AppendLine("<color=#ed6540>WhoIsTalking Settings</color>").AppendLine();
            sb.AppendLine($"  [1] Floating Nametags:  {ToggleStr(WhoIsTalkingManager.TagsEnabled)}");
            sb.AppendLine($"  [2] Voice Speaker Icon: {ToggleStr(WhoIsTalkingManager.VoiceIconEnabled)}");
            sb.AppendLine($"  [3] (steam) Badge:      {ToggleStr(WhoIsTalkingManager.ShowPlatformBadge)}");
            sb.AppendLine($"  [4] Tag Size:           <color=#66CCFF>{WhoIsTalkingManager.CurrentScaleName}</color>");
            sb.AppendLine($"  [5] Player Hz/FPS:      {ToggleStr(WhoIsTalkingManager.ShowHz)}");
            sb.AppendLine($"  [6] Modder Red Tag:     {ToggleStr(WhoIsTalkingManager.HighlightModders)}");
            sb.AppendLine();
            sb.AppendLine("Settings are saved automatically.");

            return sb.ToString();
        }

        public override void ProcessScreen(KeyBinding key)
        {
            switch (key)
            {
                case KeyBinding.one:
                    WhoIsTalkingManager.SetTagsEnabled(!WhoIsTalkingManager.TagsEnabled);
                    UpdateScreen();
                    break;

                case KeyBinding.two:
                    WhoIsTalkingManager.SetVoiceIconEnabled(!WhoIsTalkingManager.VoiceIconEnabled);
                    UpdateScreen();
                    break;

                case KeyBinding.three:
                    WhoIsTalkingManager.SetShowPlatformBadge(!WhoIsTalkingManager.ShowPlatformBadge);
                    UpdateScreen();
                    break;

                case KeyBinding.four:
                    WhoIsTalkingManager.CycleTagScale();
                    UpdateScreen();
                    break;

                case KeyBinding.five:
                    WhoIsTalkingManager.SetShowHz(!WhoIsTalkingManager.ShowHz);
                    UpdateScreen();
                    break;

                case KeyBinding.six:
                    WhoIsTalkingManager.SetHighlightModders(!WhoIsTalkingManager.HighlightModders);
                    UpdateScreen();
                    break;
            }
        }
    }
}
