using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.AI;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Interpreter for mod rules (event -> conditions -> actions). It only runs the closed set of actions in
    /// LogicSchema; mods can never execute code. Actions run one frame after the event so the game finishes
    /// activating its own objects first, and hard caps stop runaway rules.
    /// </summary>
    public class LogicEngine
    {
        private class Rule { public ModManifest Mod; public string Folder; public LogicRule Def; public int Runs; public bool Done; }
        private struct Pending { public Rule Rule; public GameEvent Event; }

        public const int MaxSpawnedEntities = 16, MaxRunsPerRule = 64, MaxPendingPerFrame = 64;

        private readonly List<Rule> rules = new List<Rule>();
        private readonly Queue<Pending> queue = new Queue<Pending>();
        private readonly Dictionary<string, EntityDef> defs = new Dictionary<string, EntityDef>();
        private readonly Dictionary<string, ModManifest> defOwner = new Dictionary<string, ModManifest>();
        private readonly List<GameObject> spawned = new List<GameObject>();
        private int notebooks;
        private GameControllerScript gc;            // null outside the school (menus, map editor)
        private float gameStartTime, timerAcc;
        public const float TimerSeconds = 5f;
        private GameObject holder;       // inactive parent so clones don't enable before they are configured

        public int Notebooks => notebooks;
        public bool TryGetDef(string id, out EntityDef def) => defs.TryGetValue(id, out def);
        public IEnumerable<EntityDef> Defs => defs.Values;

        public void Load(List<InstalledMod> orderedEnabled)
        {
            rules.Clear(); defs.Clear(); defOwner.Clear(); queue.Clear();
            foreach (var mod in orderedEnabled)
            {
                foreach (var e in mod.Manifest.entities ?? new EntityDef[0]) { defs[e.id] = e; defOwner[e.id] = mod.Manifest; }
                foreach (var r in mod.Manifest.logic ?? new LogicRule[0])
                    if (r.enabled) rules.Add(new Rule { Mod = mod.Manifest, Folder = mod.Folder, Def = r });
            }
        }

        /// <summary>Called on every scene load: forget spawned clones and per-game state.</summary>
        public void ResetGameState()
        {
            notebooks = 0; spawned.Clear();
            gc = UnityEngine.Object.FindFirstObjectByType<GameControllerScript>();
            gameStartTime = Time.time; timerAcc = 0f;
            foreach (var r in rules) { r.Runs = 0; r.Done = false; }
        }

        public void OnEvent(GameEvent e)
        {
            if (e.Name == GameEvents.NotebookCollected && e.Args != null && e.Args.TryGetValue("count", out var c)) notebooks = Convert.ToInt32(c);
            if (rules.Count == 0 || MapEditorSession.Active) return;
            foreach (var r in rules)
            {
                if (r.Done || r.Def.on != e.Name) continue;
                if (!string.IsNullOrEmpty(r.Def.onEntity) && r.Def.onEntity != e.EntityId) continue;
                if (queue.Count < 256) queue.Enqueue(new Pending { Rule = r, Event = e });
            }
        }

        /// <summary>Runs queued rules. Call once per frame.</summary>
        public void Tick()
        {
            if (gc != null && Time.timeScale > 0f)
            {
                timerAcc += Time.deltaTime;
                if (timerAcc >= TimerSeconds) { timerAcc -= TimerSeconds; EventBus.Publish(GameEvents.Timer); }
            }
            int budget = MaxPendingPerFrame;
            while (queue.Count > 0 && budget-- > 0)
            {
                var p = queue.Dequeue();
                var r = p.Rule;
                if (r.Done || r.Runs >= MaxRunsPerRule) continue;
                try
                {
                    if (!ConditionsHold(r, p.Event)) continue;
                    r.Runs++; if (r.Def.once) r.Done = true;
                    foreach (var a in r.Def.actions ?? new LogicAction[0]) Execute(r, a, p.Event);
                }
                catch (Exception ex) { Debug.LogException(ex); }
            }
        }

        // ------------------------------------------------------------------ conditions
        private bool ConditionsHold(Rule r, GameEvent e)
        {
            foreach (var c in r.Def.conditions ?? new LogicCondition[0])
            {
                switch (c.type)
                {
                    case LogicSchema.CondNotebooks:
                        if (!(notebooks >= (int)Num(c.value))) return false; break;
                    case LogicSchema.CondChance:
                        if (UnityEngine.Random.value * 100f >= Num(c.value)) return false; break;
                    case LogicSchema.CondEntityExists:
                        if (EntityId.Find(c.entity) == null) return false; break;
                    case LogicSchema.CondProperty:
                    {
                        var ent = EntityId.Find(c.entity);
                        if (ent == null || !ExposedProperties.TryGet(ent.gameObject, c.key, out var cur)) return false;
                        if (!Compare(cur, c.op, c.value)) return false; break;
                    }
                    case LogicSchema.CondItem:
                        if (gc == null || Array.IndexOf(gc.item, (int)Num(c.value)) < 0) return false; break;
                    case LogicSchema.CondSeconds:
                        if (gc == null || Time.time - gameStartTime < Num(c.value)) return false; break;
                    default: return false;
                }
            }
            return true;
        }

        private static bool Compare(object current, string op, string literal)
        {
            if (current is bool b) { bool o = literal == "true" || literal == "1"; return op == "!=" ? b != o : b == o; }
            if (current is string s) return op == "!=" ? s != literal : s == literal;
            float x = Convert.ToSingle(current, CultureInfo.InvariantCulture), y = Num(literal);
            switch (op) { case "==": return Mathf.Approximately(x, y); case "!=": return !Mathf.Approximately(x, y); case ">=": return x >= y; case "<=": return x <= y; case ">": return x > y; case "<": return x < y; }
            return false;
        }

        private static float Num(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : 0f;

        // ------------------------------------------------------------------ actions
        private void Execute(Rule r, LogicAction a, GameEvent e)
        {
            switch (a.type)
            {
                case LogicSchema.ActSpawn: Spawn(a, e); break;
                case LogicSchema.ActSetProperty:
                {
                    var ent = EntityId.Find(ResolveTarget(a.entity, e));
                    if (ent != null) ExposedProperties.TrySet(ent.gameObject, a.key, a.value);
                    break;
                }
                case LogicSchema.ActTeleport:
                {
                    var ent = EntityId.Find(ResolveTarget(a.entity, e));
                    if (ent != null && TryPosition(a, e, out var pos)) Place(ent.gameObject, pos);
                    break;
                }
                case LogicSchema.ActDespawn:
                {
                    var ent = EntityId.Find(ResolveTarget(a.entity, e));
                    if (ent != null && IsMine(ent.gameObject)) { spawned.Remove(ent.gameObject); UnityEngine.Object.Destroy(ent.gameObject); }
                    break;
                }
                case LogicSchema.ActMessage: ModOverlay.Show(a.value, a.amount); break;
                case LogicSchema.ActSound: PlaySound(r, a, e); break;
                case LogicSchema.ActItem:
                    if (gc != null && int.TryParse(a.value, out var item) && item > 0 && item < LogicSchema.Items.Length) gc.CollectItem(item);
                    break;
                case LogicSchema.ActNotebook:
                    if (gc != null) for (int i = 0, n = Mathf.Clamp(Mathf.RoundToInt(a.amount <= 0f ? 1f : a.amount), 1, 10); i < n; i++) gc.CollectNotebook();
                    break;
                case LogicSchema.ActLock:
                case LogicSchema.ActUnlock:
                {
                    var ent = EntityId.Find(ResolveTarget(a.entity, e));
                    var door = ent != null ? ent.GetComponent<DoorScript>() : null;
                    if (door == null) break;
                    if (a.type == LogicSchema.ActLock) door.LockDoor(a.amount > 0f ? a.amount : 15f); else door.UnlockDoor();
                    break;
                }
                case LogicSchema.ActLog: Debug.Log("[Mod " + r.Mod.id + "] " + a.value); break;
            }
        }

        private void PlaySound(Rule r, LogicAction a, GameEvent e)
        {
            AudioClip clip = null;
            if (!string.IsNullOrEmpty(a.value))
            {
                if (a.value.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) clip = ModRuntime.Instance != null ? ModRuntime.Instance.LoadModClip(r.Folder, a.value) : null;
                else clip = AssetCatalog.SoundAt(AssetCatalog.IndexOfSound(a.value));
            }
            if (clip == null) { Debug.LogWarning("[Mod " + r.Mod.id + "] sound not found: " + a.value); return; }
            float vol = a.amount > 0f ? Mathf.Clamp01(a.amount) : 1f;
            if (TryPosition(a, e, out var pos)) AudioSource.PlayClipAtPoint(clip, pos, vol);
            else if (ModRuntime.Instance != null) ModRuntime.Instance.Play2D(clip, vol);
        }

        private bool IsMine(GameObject go) => spawned.Contains(go);   // mods may only remove what mods spawned

        /// <summary>"$event" means the entity that triggered the event.</summary>
        private static string ResolveTarget(string id, GameEvent e) => id == "$event" ? e.EntityId : id;

        private bool TryPosition(LogicAction a, GameEvent e, out Vector3 pos)
        {
            pos = default;
            var off = new Vector3(a.offsetX, a.offsetY, a.offsetZ);
            if (!string.IsNullOrEmpty(a.atEntity))
            {
                var at = EntityId.Find(ResolveTarget(a.atEntity, e));
                if (at == null) return false;
                pos = at.transform.position + off; return true;
            }
            if (a.hasPosition) { pos = new Vector3(a.x, a.y, a.z) + off; return true; }
            return false;
        }

        private void Spawn(LogicAction a, GameEvent e)
        {
            spawned.RemoveAll(g => g == null);
            if (spawned.Count >= MaxSpawnedEntities) { Debug.LogWarning("[Mods] Entity limit reached."); return; }
            if (!defs.TryGetValue(a.entity ?? "", out var def)) return;
            if (EntityId.Find(def.id) != null) return;                                   // one instance per id
            var template = EntityId.Find(def.baseEntity);
            if (template == null) { Debug.LogWarning("[Mods] Template '" + def.baseEntity + "' is not in the scene."); return; }
            if (!TryPosition(a, e, out var pos)) pos = template.transform.position;

            if (holder == null) { holder = new GameObject("ModSpawnHolder"); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder); }
            var clone = UnityEngine.Object.Instantiate(template.gameObject, template.transform.position, template.transform.rotation, holder.transform);
            clone.name = template.gameObject.name;                                       // the game identifies Baldi by name
            var id = clone.GetComponent<EntityId>();
            id.Configure(def.id, template.Kind, template.IsEntity);                       // not active yet -> no events, no duplicate warning
            var baldi = clone.GetComponent<BaldiScript>();
            if (baldi != null) { baldi.isClone = true; baldi.endless = false; }
            clone.transform.SetParent(template.transform.parent, true);
            var agent = clone.GetComponent<NavMeshAgent>(); if (agent != null) agent.enabled = false;
            clone.transform.position = pos;
            clone.SetActive(true);
            Place(clone, pos);
            foreach (var po in def.propertyOverrides ?? new PropertyOverride[0]) ExposedProperties.TrySet(clone, po.key, po.value);
            spawned.Add(clone);
        }

        private static void Place(GameObject go, Vector3 pos)
        {
            var agent = go.GetComponent<NavMeshAgent>();
            if (agent == null) { go.transform.position = pos; return; }
            if (NavMesh.SamplePosition(pos, out var hit, 6f, NavMesh.AllAreas)) pos = hit.position;
            else Debug.LogWarning("[Mods] No NavMesh near " + pos + "; the entity may not move.");
            agent.enabled = false; go.transform.position = pos; agent.enabled = true;
            if (agent.isOnNavMesh) agent.Warp(pos);
        }
    }
}
