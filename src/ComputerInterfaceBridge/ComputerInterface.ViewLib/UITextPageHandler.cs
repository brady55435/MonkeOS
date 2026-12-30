using System;
using UnityEngine;

namespace ComputerInterface.ViewLib;

public class UITextPageHandler : UIPageHandler
{
	private string[] _lines;

	public UITextPageHandler(EKeyboardKey prevKey, EKeyboardKey nextKey)
		: base(prevKey, nextKey)
	{
	}

	public UITextPageHandler()
	{
	}

	public void SetText(string text)
	{
		SetLines(text.Split('\n'));
	}

	public void SetLines(string[] lines)
	{
		_lines = lines;
		base.MaxPage = Mathf.CeilToInt((float)lines.Length / (float)base.EntriesPerPage) - 1;
		base.CurrentPage = 0;
		base.ItemsOnScreen = Math.Min(base.EntriesPerPage, _lines.Length);
	}

	public string[] GetLinesForPage(int page)
	{
		if (_lines == null)
		{
			Debug.LogError("Lines are not set yet\nPlease set the lines first");
		}
		int num = base.EntriesPerPage * page;
		base.ItemsOnScreen = Math.Min(base.EntriesPerPage, _lines.Length - num);
		string[] array = new string[base.ItemsOnScreen];
		for (int i = 0; i < base.ItemsOnScreen; i++)
		{
			array[i] = _lines[num + i];
		}
		return array;
	}

	public string[] GetLinesForCurrentPage()
	{
		return GetLinesForPage(base.CurrentPage);
	}

	public string GetTextForPage(int page)
	{
		return string.Join("\n", GetLinesForPage(page));
	}

	public string GetTextForCurrentPage()
	{
		return GetTextForPage(base.CurrentPage);
	}
}
