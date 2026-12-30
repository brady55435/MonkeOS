using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using ComputerInterface.Interfaces;
using ComputerInterface.Views;
using UnityEngine;

namespace ComputerInterface.ViewLib;

public class ComputerView : IComputerView, INotifyPropertyChanged
{
	public static int SCREEN_WIDTH = 52;

	public static int SCREEN_HEIGHT = 12;

	public string PrimaryColor = "ed6540";

	protected string _text;

	public string Text
	{
		get
		{
			return _text;
		}
		set
		{
			SetProperty(ref _text, value, "Text");
		}
	}

	public Type CallerViewType { get; set; }

	public event ComputerViewSwitchEventHandler OnViewSwitchRequest;

	public event ComputerViewChangeBackgroundEventHandler OnChangeBackgroundRequest;

	public event PropertyChangedEventHandler PropertyChanged;

	public virtual void SetText(StringBuilder str)
	{
		Text = str.ToString();
	}

	public virtual void SetText(Action<StringBuilder> builderCallback)
	{
		StringBuilder stringBuilder = new StringBuilder();
		builderCallback(stringBuilder);
		SetText(stringBuilder);
	}

	public virtual void OnKeyPressed(EKeyboardKey key)
	{
	}

	public virtual void OnShow(object[] args)
	{
		RaisePropertyChanged("Text");
	}

	public void ShowView<T>(params object[] args)
	{
		ShowView(typeof(T), args);
	}

	public void ShowView(Type type, params object[] args)
	{
		this.OnViewSwitchRequest?.Invoke(new ComputerViewSwitchEventArgs(GetType(), type, args));
	}

	public void ReturnView()
	{
		ShowView(CallerViewType);
	}

	public void ReturnToMainMenu()
	{
		ShowView<MainMenuView>(Array.Empty<object>());
	}

	public void SetBackground(Texture texture, Color? color = null)
	{
		ComputerViewChangeBackgroundEventArgs args = new ComputerViewChangeBackgroundEventArgs(texture, color);
		this.OnChangeBackgroundRequest?.Invoke(args);
	}

	public void RevertBackground()
	{
		this.OnChangeBackgroundRequest?.Invoke(null);
	}

	public async Task ShowSplashForDuration(Texture texture, int ms)
	{
		string text = Text;
		Text = "";
		SetBackground(texture);
		await Task.Delay(ms);
		RevertBackground();
		Text = text;
	}

	protected bool SetProperty<T>(ref T storage, T value, [CallerMemberName] string propertyName = null)
	{
		if (EqualityComparer<T>.Default.Equals(storage, value))
		{
			return false;
		}
		storage = value;
		RaisePropertyChanged(propertyName);
		return true;
	}

	protected void RaisePropertyChanged([CallerMemberName] string propertyName = null)
	{
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
	}
}
