using UnityEngine;

namespace Pepeyo.Modding.UI
{
    /// <summary>
    /// References the game's own button art (Back, Back_Selected) and the new buttons drawn in the same
    /// style (ButtonTextures/Mods/*), plus COMIC.ttf. Loaded from Resources/ModUISkin.asset.
    /// </summary>
    public class ModUISkin : ScriptableObject
    {
        public Sprite modManager, modManagerSel;
        public Sprite importZip, importZipSel;
        public Sprite modCreator, modCreatorSel;
        public Sprite export, exportSel;
        public Sprite delete, deleteSel;
        public Sprite on, onSel;
        public Sprite off, offSel;
        public Sprite back, backSel;
        public Font font;

        private static ModUISkin cached;
        public static ModUISkin Load() => cached != null ? cached : (cached = Resources.Load<ModUISkin>("ModUISkin"));
    }
}
