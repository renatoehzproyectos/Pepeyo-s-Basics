using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>The School of the original game as a level (Resources/OriginalSchoolLevel.json, extracted from the School scene):
    /// the Level Editor opens it by default so you start from the real map and change it.</summary>
    public static class OriginalSchool
    {
        public static LevelData Load()
        {
            var t = Resources.Load<TextAsset>("OriginalSchoolLevel");
            if (t == null) { Debug.LogWarning("[LevelEditor] Resources/OriginalSchoolLevel.json missing; starting blank."); return LevelOps.New(); }
            var d = JsonUtility.FromJson<LevelData>(t.text);
            return d != null && LevelOps.Validate(d) == null ? d : LevelOps.New();
        }
    }
}
