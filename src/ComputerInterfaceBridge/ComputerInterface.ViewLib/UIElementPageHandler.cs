using System;
using UnityEngine;

namespace ComputerInterface.ViewLib;

public class UIElementPageHandler<T> : UIPageHandler
{
	private T[] _elements;

	public UIElementPageHandler(EKeyboardKey prevKey, EKeyboardKey nextKey)
		: base(prevKey, nextKey)
	{
	}

	public UIElementPageHandler()
	{
	}

	public void SetElements(T[] elements)
	{
		_elements = elements;
		base.MaxPage = Mathf.CeilToInt((float)elements.Length / (float)base.EntriesPerPage) - 1;
		base.CurrentPage = 0;
		base.ItemsOnScreen = Math.Min(base.EntriesPerPage, _elements.Length);
	}

	public void EnumarateElements(int page, Action<T, int> elementCallback)
	{
		if (elementCallback != null)
		{
			T[] elementsForPage = GetElementsForPage(page);
			for (int i = 0; i < elementsForPage.Length; i++)
			{
				elementCallback(elementsForPage[i], i);
			}
		}
	}

	public void EnumarateElements(Action<T, int> elementCallback)
	{
		if (elementCallback != null)
		{
			T[] elementsForPage = GetElementsForPage(base.CurrentPage);
			for (int i = 0; i < elementsForPage.Length; i++)
			{
				elementCallback(elementsForPage[i], i);
			}
		}
	}

	public T[] GetElementsForPage(int page)
	{
		if (_elements == null)
		{
			Debug.LogError("Elements are not set yet\nPlease set the lines first");
			return null;
		}
		int num = base.EntriesPerPage * page;
		base.ItemsOnScreen = Math.Min(base.EntriesPerPage, _elements.Length - num);
		T[] array = new T[base.ItemsOnScreen];
		for (int i = 0; i < base.ItemsOnScreen; i++)
		{
			array[i] = _elements[num + i];
		}
		return array;
	}
}
