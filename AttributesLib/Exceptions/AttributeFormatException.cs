using System;

namespace AttributesLib.Exceptions
{
    public sealed class AttributeFormatException : FormatException
    {
        public AttributeFormatException(string message) : base(message) { }
    }
}
