using System;

namespace OniBridge
{
    /// <summary>Očekávaná chyba dotazu (špatný parametr, nenačtená kolonie). Text se vrací volajícímu.</summary>
    internal sealed class BridgeException : Exception
    {
        public BridgeException(string message) : base(message) { }
    }
}
