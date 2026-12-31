using System;
using ComputerInterface.Enumerations;
using UnityEngine;

namespace ComputerInterface.Behaviors.UI
{
    public class UIElementPageHandler<T> : UIPageHandler
    {
        private T[] _elements;

        public UIElementPageHandler(EKeyboardButton previousButton, EKeyboardButton nextButton) : base(previousButton, nextButton) { }

        public UIElementPageHandler() { }

        public void SetElements(T[] elements)
        {
            _elements = elements;
            MaximumPage = Mathf.CeilToInt((float)elements.Length / EntriesPerPage) - 1;
            CurrentPage = 0;
            ItemsOnScreen = Math.Min(EntriesPerPage, _elements.Length);
        }

        public void EnumerateElements(int page, Action<T, int> elementCallback)
        {
            if (elementCallback == null)
                return;

            T[] elements = GetElementsForPage(page);
            for (int i = 0; i < elements.Length; i++)
                elementCallback(elements[i], i);
        }

        public void EnumerateElements(Action<T, int> elementCallback)
        {
            if (elementCallback == null)
                return;

            T[] elements = GetElementsForPage(CurrentPage);
            for (int i = 0; i < elements.Length; i++)
                elementCallback(elements[i], i);
        }

        public T[] GetElementsForPage(int page)
        {
            if (_elements == null)
            {
                Debug.LogError("[ComputerInterface] Elements are not set yet. Please set the lines first.");
                return null;
            }

            int startIndex = EntriesPerPage * page;
            ItemsOnScreen = Math.Min(EntriesPerPage, _elements.Length - startIndex);
            T[] pageElements = new T[ItemsOnScreen];
            for (int i = 0; i < ItemsOnScreen; i++)
                pageElements[i] = _elements[startIndex + i];

            return pageElements;
        }
    }
}
