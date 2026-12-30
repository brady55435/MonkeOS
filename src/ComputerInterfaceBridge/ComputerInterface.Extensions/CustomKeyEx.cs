namespace ComputerInterface.Extensions;

public static class CustomKeyEx
{
	public static bool IsFunctionKey(this EKeyboardKey key)
	{
		if ((uint)key > 35u)
		{
			return (uint)key < 47u;
		}
		return false;
	}

	public static bool IsNumberKey(this EKeyboardKey key)
	{
		return (uint)key <= 9u;
	}

	public static bool TryParseNumber(this EKeyboardKey key, out int num)
	{
		if (key.IsNumberKey())
		{
			num = (int)key;
			return true;
		}
		num = 0;
		return false;
	}

	public static bool InRange(this EKeyboardKey key, char from, char to)
	{
		char c = key.ToString().ToLower()[0];
		if (c >= from)
		{
			return c <= to;
		}
		return false;
	}
}
