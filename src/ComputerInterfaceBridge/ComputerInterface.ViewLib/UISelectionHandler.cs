using System;

namespace ComputerInterface.ViewLib;

public class UISelectionHandler
{
	public int CurrentSelectionIndex;

	public int Min;

	private readonly EKeyboardKey _upKey;

	private readonly EKeyboardKey _downKey;

	private readonly EKeyboardKey _selectKey;

	private readonly bool _canSelect;

	private string _startSelected;

	private string _endSelected;

	private string _startNormal;

	private string _endNormal;

	public int MaxIdx { get; set; }

	public event Action<int> OnSelected;

	public UISelectionHandler(EKeyboardKey upKey, EKeyboardKey downKey, EKeyboardKey selectKey)
	{
		_upKey = upKey;
		_downKey = downKey;
		_selectKey = selectKey;
		_canSelect = true;
	}

	public UISelectionHandler(EKeyboardKey upKey, EKeyboardKey downKey)
	{
		_upKey = upKey;
		_downKey = downKey;
	}

	public bool HandleKeypress(EKeyboardKey key)
	{
		if (key == _upKey)
		{
			MoveSelectionUp();
			return true;
		}
		if (key == _downKey)
		{
			MoveSelectionDown();
			return true;
		}
		if (_canSelect && key == _selectKey)
		{
			this.OnSelected?.Invoke(CurrentSelectionIndex);
			return true;
		}
		return false;
	}

	public void MoveSelectionUp()
	{
		CurrentSelectionIndex--;
		ClampSelection();
	}

	public void MoveSelectionDown()
	{
		CurrentSelectionIndex++;
		ClampSelection();
	}

	public void ConfigureSelectionIndicator(string startSelected, string EndSelected, string startNormal, string endNormal)
	{
		_startSelected = startSelected;
		_endSelected = EndSelected;
		_startNormal = startNormal;
		_endNormal = endNormal;
	}

	public string GetIndicatedText(int idx, int current, string text)
	{
		if (idx == current)
		{
			return _startSelected + text + _endSelected;
		}
		return _startNormal + text + _endNormal;
	}

	public string GetIndicatedText(int idx, string text)
	{
		return GetIndicatedText(idx, CurrentSelectionIndex, text);
	}

	private void ClampSelection()
	{
		if (CurrentSelectionIndex > MaxIdx)
		{
			CurrentSelectionIndex = MaxIdx;
		}
		else if (CurrentSelectionIndex < Min)
		{
			CurrentSelectionIndex = Min;
		}
	}
}
