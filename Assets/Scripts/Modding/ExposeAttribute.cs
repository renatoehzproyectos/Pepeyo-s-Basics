using System;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Marks a field/property as readable and writable by the Studio, the mod runtime and the
    /// multiplayer server. Supported types: float, int, bool, string, Vector3, Color.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false)]
    public sealed class ExposeAttribute : Attribute
    {
        public string Label;
        public string Group;
        public float Min = float.NegativeInfinity;
        public float Max = float.PositiveInfinity;
        /// <summary>If true the multiplayer host may change it in the middle of a match.</summary>
        public bool HostEditableInGame = true;

        public ExposeAttribute() { }
        public ExposeAttribute(string label) { Label = label; }
    }
}
