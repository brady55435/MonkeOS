using System;

namespace GorillaComputer.RealCI.ViewLib
{
    public class UITextInputHandler
    {
        public string Text { get; set; } = "";
        public Func<string, bool> Validator { get; set; }

        public bool IsValid
        {
            get
            {
                if (Validator == null) return true;
                return Validator(Text);
            }
        }

        public bool HandleKey(EKeyboardKey key)
        {
            if (key == EKeyboardKey.Delete)
            {
                DeleteChar();
                return true;
            }
            if (key.TryParseNumber(out int num))
            {
                TypeChar(num.ToString());
                return true;
            }
            if (!key.IsFunctionKey())
            {
                TypeChar(key.ToString());
                return true;
            }
            return false;
        }

        public void DeleteChar()
        {
            if (Text.Length > 0)
            {
                Text = Text.Substring(0, Text.Length - 1);
            }
        }

        public void TypeChar(string c)
        {
            Text += c;
        }
    }
}
