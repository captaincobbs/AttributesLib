using System;

namespace AttributesLib.Exceptions
{
    public class DuplicateNamespaceKeyException : Exception
    {
        public DuplicateNamespaceKeyException(string message) : base(message) { }
    }
}
