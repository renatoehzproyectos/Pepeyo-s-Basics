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
        public static int AssignOpenScene()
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
            return added;
        }

        /// <summary>One click: assigns IDs in every Build Settings scene, saves them, then exports the Asset Catalog with previews.</summary>
        [MenuItem("Pepeyo/Modding/PREPARE EVERYTHING (IDs + Asset Catalog)")]
        public static void PrepareAll() => Prepare(true);

        /// <summary>Headless entry for CI: -executeMethod Pepeyo.Editor.Modding.EntityIdTools.PrepareAllCI</summary>
        public static void PrepareAllCI() => Prepare(false);

        private static void Prepare(bool interactive)
        {
            if (interactive && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            int total = 0;
            try
            {
                foreach (var sc in EditorBuildSettings.scenes.Where(x => x.enabled))
                {
                    EditorSceneManager.OpenScene(sc.path, OpenSceneMode.Single);
                    int n = AssignOpenScene();
                    total += n;
                    if (n > 0) EditorSceneManager.SaveOpenScenes();
                }
            }
            finally { if (setup != null && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup); }
            Debug.Log("[Modding] " + total + " new EntityId(s) in all scenes. Exporting catalog...");
            AssetCatalogExporter.WithPreviews();
            Pepeyo.Modding.EditorTools.OriginalSchoolShellBuilder.Build();
            if (interactive) EditorUtility.DisplayDialog("Pepeyo modding", "Done. Now build the game again (Build Settings > WebGL).", "OK");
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
