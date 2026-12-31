using System.Text;
using UnityEngine;

namespace ComputerInterface.Extensions;

public static class StringBuilderEx
{
	public static StringBuilder AppendClr(this StringBuilder str, string text, string color)
	{
		return EndColor(BeginColor(str, color).Append(text));
	}

	public static StringBuilder BeginColor(this StringBuilder str, string color)
	{
		if (color[0] != '#')
		{
			color = "#" + color;
		}
		return str.Append("<color=" + color + ">");
	}

	public static StringBuilder BeginColor(this StringBuilder str, Color color)
	{
		return BeginColor(str, ColorUtility.ToHtmlStringRGB(color));
	}

	public static StringBuilder EndColor(this StringBuilder str)
	{
		return str.Append("</color>");
	}

	public static StringBuilder BeginAlign(this StringBuilder str, string align)
	{
		return str.Append("<align=\"" + align + "\">");
	}

	public static StringBuilder EndAlign(this StringBuilder str)
	{
		return str.Append("</align>");
	}

	public static StringBuilder BeginCenter(this StringBuilder str)
	{
		return BeginAlign(str, "center");
	}

	public static StringBuilder Repeat(this StringBuilder str, string toRepeat, int repeatNum)
	{
		for (int i = 0; i < repeatNum; i++)
		{
			str.Append(toRepeat);
		}
		return str;
	}

	public static StringBuilder AppendLines(this StringBuilder str, int numOfLines)
	{
		Repeat(str, "\n", numOfLines);
		return str;
	}

	public static StringBuilder BeginMono(this StringBuilder str, int spacing = 58)
	{
		str.Append("<mspace=58>");
		return str;
	}

	public static StringBuilder EndMono(this StringBuilder str)
	{
		str.Append("</mspace>");
		return str;
	}

	public static StringBuilder AppendMono(this StringBuilder str, string text, int spacing = 58)
	{
		EndMono(BeginMono(str, spacing).Append(text));
		return str;
	}

	public static StringBuilder AppendSize(this StringBuilder str, string text, int size)
	{
		str.Append($"<size={size}%>").Append(text).Append("</size>");
		return str;
	}

	public static StringBuilder BeginVOffset(this StringBuilder str, float offset)
	{
		str.Append($"<voffset={offset}em>");
		return str;
	}

	public static StringBuilder EndVOffset(this StringBuilder str)
	{
		str.Append("</voffset>");
		return str;
	}

	public static StringBuilder MakeBar(this StringBuilder str, char chr, int length, float offset, string color = null)
	{
		BeginVOffset(str, offset);
		if (color != null)
		{
			BeginColor(str, color);
		}
		Repeat(str, chr.ToString(), length);
		if (color != null)
		{
			EndColor(str);
		}
		EndVOffset(str);
		return str;
	}

	public static string Clamp(this string str, int length)
	{
		if (str.Length > length)
		{
			return str.Substring(0, length - 3) + "...";
		}
		return str;
	}
}
