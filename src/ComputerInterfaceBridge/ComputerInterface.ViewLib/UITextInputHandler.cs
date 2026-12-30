using System;
using ComputerInterface.Extensions;

namespace ComputerInterface.ViewLib;

public class UITextInputHandler
{
	public string Text;

	public Func<string, bool> Validator;

	public bool IsValid
	{
		get
		{
			if (Validator == null)
			{
				return false;
			}
			return Validator(Text);
		}
	}

	public bool HandleKey(EKeyboardKey key)
	{
		switch (key)
		{
		case EKeyboardKey.Delete:
			DeleteChar();
			return true;
		case EKeyboardKey.Space:
			AddSpace();
			return true;
		default:
			if (key.IsFunctionKey())
			{
				return false;
			}
			TypeChar(key);
			return true;
		}
	}

	private void TypeChar(EKeyboardKey key)
	{
		if (key.TryParseNumber(out var num))
		{
			Text += num;
		}
		else
		{
			Text += key;
		}
	}

	public void AddSpace()
	{
		Text += " ";
	}

	public void DeleteChar()
	{
		if (Text.Length != 0)
		{
			Text = Text.Substring(0, Text.Length - 1);
		}
	}
}
