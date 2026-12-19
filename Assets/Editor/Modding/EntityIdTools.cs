using System;
using System.Collections.Generic;
using System.Linq;
using Pepeyo.Modding;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Pepeyo.Editor.Modding
{
    /// <summary>
    /// Editor tool that gives every entity / map object a fixed EntityId.
    /// Run it on a scene (School, TestRoom...). Existing ids are NEVER changed, so mods stay valid.
    /// </summary>
    public static class EntityIdTools
    {
        // component type -> isEntity (true = character/NPC, false = map object)
        private static readonly (Type type, bool entity)[] Targets =
        {
            (typeof(BaldiScript), true), (typeof(PlaytimeScript), true), (typeof(PrincipalScript), true),
            (typeof(BullyScript), true), (typeof(FirstPrizeScript), true), (typeof(CraftersScript), true),
            (typeof(SweepScript), true),
            (typeof(NotebookScript), false), (typeof(DoorScript), false), (typeof(SwingingDoorScript), false),
            (typeof(PickupScript), false),
        };

        [MenuItem("Pepeyo/Modding/Assign Entity IDs (open scene)")]
        public static void AssignOpenScene()
        {
            int added = 0;
            var used = new HashSet<string>(
                Resources.FindObjectsOfTypeAll<EntityId>().Where(e => e.gameObject.scene.IsValid() && !string.IsNullOrEmpty(e.Id)).Select(e => e.Id));

            foreach (var (type, entity) in Targets)
            {
                string kind = type.Name.Replace("Script", "");
                var comps = Resources.FindObjectsOfTypeAll(type).Cast<Component>()
                    .Where(c => c.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(c))
                    .OrderBy(c => HierarchyPath(c.transform), StringComparer.Ordinal)   // deterministic order
                    .ToList();

                int n = 0;
                foreach (var c in comps)
                {
                    n++;
                    var eid = c.GetComponent<EntityId>();
                    if (eid != null && !string.IsNullOrEmpty(eid.Id)) continue;   // never change an existing id
                    string candidate = comps.Count == 1 ? kind : kind + "_" + n.ToString("00");
                    while (used.Contains(candidate)) candidate += "_x";
                    used.Add(candidate);
                    if (eid == null) eid = Undo.AddComponent<EntityId>(c.gameObject);
                    Undo.RecordObject(eid, "Assign EntityId");
                    eid.EditorSetup(candidate, kind, entity);
                    EditorUtility.SetDirty(eid);
                    added++;
                }
            }
            if (added > 0) EditorSceneManager.MarkAllScenesDirty();
            Debug.Log("[Modding] Assigned " + added + " new EntityId(s). Save the scene to keep them.");
        }

        [MenuItem("Pepeyo/Modding/Validate Entity IDs (open scene)")]
        public static void Validate()
        {
            var all = Resources.FindObjectsOfTypeAll<EntityId>().Where(e => e.gameObject.scene.IsValid()).ToList();
            var dup = all.Where(e => !string.IsNullOrEmpty(e.Id)).GroupBy(e => e.Id).Where(g => g.Count() > 1).ToList();
            foreach (var g in dup) Debug.LogError("[Modding] Duplicate EntityId '" + g.Key + "' on: " + string.Join(", ", g.Select(e => e.name)));
            foreach (var e in all.Where(e => string.IsNullOrEmpty(e.Id))) Debug.LogWarning("[Modding] Empty EntityId on " + e.name, e);
            Debug.Log("[Modding] Validated " + all.Count + " EntityId(s): " + dup.Count + " duplicate group(s).");
        }

        private static string HierarchyPath(Transform t)
        {
            var s = t.name;
            while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }
    }
}
