using System;
using System.ComponentModel;
using ComputerInterface.ViewLib;

namespace ComputerInterface.Interfaces;

public interface IComputerView : INotifyPropertyChanged
{
	string Text { get; set; }

	Type CallerViewType { get; set; }

	event ComputerViewSwitchEventHandler OnViewSwitchRequest;

	event ComputerViewChangeBackgroundEventHandler OnChangeBackgroundRequest;

	void OnKeyPressed(EKeyboardKey key);

	void OnShow(object[] args);
}
