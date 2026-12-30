using System.Text;
using UnityEngine;

namespace GorillaComputer.RealCI.ViewLib
{
    public static class StringBuilderEx
    {
        public static StringBuilder AppendClr(this StringBuilder sb, string text, string color)
        {
            return sb.BeginColor(color).Append(text).EndColor();
        }

        public static StringBuilder BeginColor(this StringBuilder sb, string color)
        {
            return sb.Append("<color=#").Append(color).Append(">");
        }

        public static StringBuilder BeginColor(this StringBuilder sb, Color color)
        {
            return sb.BeginColor(ColorUtility.ToHtmlStringRGB(color));
        }

        public static StringBuilder EndColor(this StringBuilder sb)
        {
            return sb.Append("</color>");
        }

        public static StringBuilder BeginCenter(this StringBuilder sb)
        {
            return sb.Append("<align=\"center\">");
        }

        public static StringBuilder BeginAlign(this StringBuilder sb, string alignment)
        {
            return sb.Append("<align=\"").Append(alignment).Append("\">");
        }

        public static StringBuilder EndAlign(this StringBuilder sb)
        {
            return sb.Append("</align>");
        }

        public static StringBuilder Repeat(this StringBuilder sb, string str, int count)
        {
            for (int i = 0; i < count; i++)
            {
                sb.Append(str);
            }
            return sb;
        }

        public static StringBuilder Repeat(this StringBuilder sb, char c, int count)
        {
            return sb.Append(c, count);
        }

        public static StringBuilder AppendLines(this StringBuilder sb, int count)
        {
            for (int i = 0; i < count; i++)
            {
                sb.AppendLine();
            }
            return sb;
        }

        public static StringBuilder MakeBar(this StringBuilder sb, char barChar, int length, float size = 0f, string color = null)
        {
            if (size != 0f)
            {
                sb.Append($"<size={size}>");
            }
            if (color != null)
            {
                sb.BeginColor(color);
            }
            sb.Repeat(barChar, length);
            if (color != null)
            {
                sb.EndColor();
            }
            if (size != 0f)
            {
                sb.Append("</size>");
            }
            sb.AppendLine();
            return sb;
        }
    }
}
