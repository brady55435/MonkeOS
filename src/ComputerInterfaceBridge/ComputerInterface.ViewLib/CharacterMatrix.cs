using System.Text;
using UnityEngine;

namespace ComputerInterface.ViewLib;

public class CharacterMatrix
{
	public char[,] CharMatrix;

	public CharacterMatrix()
	{
		CharMatrix = new char[ComputerView.SCREEN_HEIGHT, ComputerView.SCREEN_WIDTH];
	}

	public void InsertText(string text, int x, int y)
	{
		if (text.Length + x >= ComputerView.SCREEN_WIDTH)
		{
			Debug.LogError("[CharacterMatrix] Text is out of screen bounds");
		}
		for (int i = x; i < text.Length; i++)
		{
			InsertChar(text[i], x, y);
		}
	}

	public void InsertChar(char c, int x, int y)
	{
		CharMatrix[y, x] = c;
	}

	public void Clear()
	{
		for (int i = 0; i < CharMatrix.GetLength(0); i++)
		{
			for (int j = 0; j < CharMatrix.GetLength(1); j++)
			{
				CharMatrix[i, j] = ' ';
			}
		}
	}

	public override string ToString()
	{
		int length = CharMatrix.GetLength(1);
		int length2 = CharMatrix.GetLength(0);
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < length2; i++)
		{
			for (int j = 0; j < length; j++)
			{
				stringBuilder.Append(CharMatrix[i, j]);
			}
			if (i != length2 - 1)
			{
				stringBuilder.AppendLine();
			}
		}
		return stringBuilder.ToString();
	}
}
