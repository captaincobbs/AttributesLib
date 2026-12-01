using System;

namespace AttributesLib.Exceptions
{
    public class RegistryLockedException : Exception
    {
        public RegistryLockedException(string message) : base(message) { }
    }
}
