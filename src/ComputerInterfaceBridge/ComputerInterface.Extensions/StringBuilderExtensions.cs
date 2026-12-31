using System.Text;
using UnityEngine;

namespace ComputerInterface.Extensions
{
    public static class StringBuilderExtensions
    {
        public static StringBuilder AppendClr(this StringBuilder stringBuilder, string text, string color)
        {
            BeginColor(stringBuilder, color);
            stringBuilder.Append(text);
            return EndColor(stringBuilder);
        }

        public static StringBuilder BeginColor(this StringBuilder stringBuilder, string color)
        {
            if (color[0] != '#')
                color = "#" + color;
            return stringBuilder.Append($"<color={color}>");
        }

        public static StringBuilder BeginColor(this StringBuilder stringBuilder, Color color) =>
            BeginColor(stringBuilder, ColorUtility.ToHtmlStringRGB(color));

        public static StringBuilder EndColor(this StringBuilder stringBuilder) => stringBuilder.Append("</color>");

        public static StringBuilder BeginAlign(this StringBuilder stringBuilder, string align) =>
            stringBuilder.Append($"<align=\"{align}\">");

        public static StringBuilder EndAlign(this StringBuilder stringBuilder) => stringBuilder.Append("</align>");

        public static StringBuilder BeginCenter(this StringBuilder stringBuilder) => BeginAlign(stringBuilder, "center");

        public static StringBuilder Repeat(this StringBuilder stringBuilder, string toRepeat, int repeatNumber)
        {
            for (int i = 0; i < repeatNumber; i++)
                stringBuilder.Append(toRepeat);

            return stringBuilder;
        }

        public static StringBuilder AppendLines(this StringBuilder stringBuilder, int numberOfLines)
        {
            Repeat(stringBuilder, "\n", numberOfLines);
            return stringBuilder;
        }

        public static StringBuilder BeginMono(this StringBuilder stringBuilder)
        {
            stringBuilder.Append("<mspace=58>");
            return stringBuilder;
        }

        public static StringBuilder EndMono(this StringBuilder stringBuilder)
        {
            stringBuilder.Append("</mspace>");
            return stringBuilder;
        }

        public static StringBuilder AppendMono(this StringBuilder stringBuilder, string text)
        {
            BeginMono(stringBuilder);
            stringBuilder.Append(text);
            return EndMono(stringBuilder);
        }

        public static StringBuilder AppendSize(this StringBuilder stringBuilder, string text, int size)
        {
            stringBuilder.Append($"<size={size}%>").Append(text).Append("</size>");
            return stringBuilder;
        }

        public static StringBuilder BeginVOffset(this StringBuilder stringBuilder, float offset)
        {
            stringBuilder.Append($"<voffset={offset}em>");
            return stringBuilder;
        }

        public static StringBuilder EndVOffset(this StringBuilder stringBuilder)
        {
            stringBuilder.Append("</voffset>");
            return stringBuilder;
        }

        public static StringBuilder MakeBar(this StringBuilder stringBuilder, char chr, int length, float offset, string color = null)
        {
            BeginVOffset(stringBuilder, offset);
            if (color != null)
                BeginColor(stringBuilder, color);
            Repeat(stringBuilder, chr.ToString(), length);
            if (color != null)
                EndColor(stringBuilder);
            EndVOffset(stringBuilder);
            return stringBuilder;
        }
    }
}
