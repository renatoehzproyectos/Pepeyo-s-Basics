using System;
using System.Collections.Generic;

namespace Pepeyo.Modding
{
    /// <summary>mod.json at the root of a mod .zip. JSON + PNG only, never code.</summary>
    [Serializable]
    public class ModManifest
    {
        public string id;                 // [a-z0-9_-]{3,40}
        public string name;
        public string version = "1.0.0";
        public string author;
        public string description;
        public string[] dependencies = new string[0];       // other mod ids
        public SpriteOverride[] spriteOverrides = new SpriteOverride[0];
        public PropertyOverride[] propertyOverrides = new PropertyOverride[0];
        // Phase 3+: entities[], logic[], mapPatches[]
    }

    /// <summary>Replaces every sprite/texture called <c>target</c> with a PNG from the mod.</summary>
    [Serializable]
    public class SpriteOverride
    {
        public string target;   // original sprite/texture name, e.g. "Baldi_Wave0000"
        public string file;     // path inside the zip, e.g. "sprites/baldi_wave0.png"
    }

    /// <summary>Sets an [Expose]d property on an entity when it appears.</summary>
    [Serializable]
    public class PropertyOverride
    {
        public string entity;   // EntityId, e.g. "Baldi"
        public string key;      // e.g. "BaldiScript.speed"
        public string value;    // parsed to the property's type
    }

    public class InstalledMod
    {
        public ModManifest Manifest;
        public string Folder;
        public bool Enabled;
    }
}
