using System;

namespace GorillaComputer.Models
{
    [AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = false)]
    public sealed class ComputerScannableAttribute : Attribute;
}
