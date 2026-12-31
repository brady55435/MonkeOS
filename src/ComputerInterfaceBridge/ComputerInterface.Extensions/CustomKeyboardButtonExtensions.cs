using ComputerInterface.Enumerations;

namespace ComputerInterface.Extensions
{
    public static class CustomKeyboardButtonExtensions
    {
        public static bool IsFunctionKey(this EKeyboardButton keyboardButton)
        {
            uint index = (uint)keyboardButton;
            return index > 37 && index < 49;
        }

        public static bool IsNumberKey(this EKeyboardButton keyboardButton)
        {
            uint index = (uint)keyboardButton;
            return index <= 9;
        }

        public static bool TryParseNumber(this EKeyboardButton keyboardButton, out int number)
        {
            if (keyboardButton.IsNumberKey())
            {
                number = (int)keyboardButton;
                return true;
            }

            number = 0;
            return false;
        }

        public static bool InRange(this EKeyboardButton keyboardButton, char from, char to)
        {
            char chr = keyboardButton.ToString().ToLowerInvariant()[0];
            return chr >= from && chr <= to;
        }
    }
}
