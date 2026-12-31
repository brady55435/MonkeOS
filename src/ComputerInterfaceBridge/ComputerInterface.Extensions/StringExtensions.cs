namespace ComputerInterface.Extensions
{
    public static class StringExtensions
    {
        public static string Clamp(this string str, int length)
        {
            if (str.Length <= length)
                return str;

            string newStr = str[..(length - 3)];
            return newStr + "...";
        }
    }
}
