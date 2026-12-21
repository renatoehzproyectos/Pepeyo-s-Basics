using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pepeyo.Modding
{
    /// <summary>Jumping, driving, custom items, pickups, bars, touch buttons, cutscenes and screen shaders.</summary>
    public partial class ModEffects
    {
        private class Jump { public PlayerScript Player; public Transform Sprite; public Vector3 SpriteBase; public float Base, Height, Start, Seconds; }
        private class Car { public NavMeshAgent Agent; public string Id, Target; public float Speed, Acceleration, Turn, Until, LastSpeed, OldSpeed, OldAcceleration, OldTurn; public AudioSource Engine; }
        private class Bar { public RectTransform Root, Fill; public string Variable; public float Max; }
        private class Pickup { public Transform T; public string Name; public Texture Icon; public bool Consumable; }
        private class Cutscene { public RawImage Screen; public List<Texture2D> Frames = new List<Texture2D>(); public float PerFrame, Elapsed, OldTimeScale; public bool Pause; public AudioSource Audio; }

        private readonly Dictionary<GameObject, Jump> jumps = new Dictionary<GameObject, Jump>();
        private readonly Dictionary<NavMeshAgent, Car> cars = new Dictionary<NavMeshAgent, Car>();
        private readonly Dictionary<string, Bar> bars = new Dictionary<string, Bar>();
        private readonly List<Pickup> pickups = new List<Pickup>();
        private Cutscene cutscene;
        public const string CutsceneEnded = "cutscene_end", WallBump = "wall_bump";

        // ------------------------------------------------------------- jump
        public void DoJump(GameObject go, float height, float seconds)
        {
            if (jumps.ContainsKey(go) || height <= 0f) return;
            var j = new Jump { Height = height, Seconds = seconds > 0f ? seconds : 0.7f, Start = Time.time, Player = go.GetComponent<PlayerScript>() };
            if (j.Player != null) j.Base = j.Player.height;
            else
            {
                var sr = go.GetComponentInChildren<SpriteRenderer>(true); if (sr == null) return;
                j.Sprite = sr.transform; j.SpriteBase = sr.transform.localPosition;
            }
            jumps[go] = j;
        }

        // ------------------------------------------------------------- car-style movement
        public void Drive(GameObject go, string id, string target, float speed, float acceleration, float turn, float seconds, AudioClip engine)
        {
            var agent = go.GetComponent<NavMeshAgent>(); if (agent == null) return;
            if (cars.TryGetValue(agent, out var old)) StopCar(old);
            if (speed <= 0f) return;
            var c = new Car { Agent = agent, Id = id, Target = string.IsNullOrEmpty(target) ? LogicSchema.PlayerId : target, Speed = speed,
                Acceleration = acceleration > 0f ? acceleration : 40f, Turn = turn > 0f ? turn : 120f, Until = seconds > 0f ? Time.time + seconds : float.MaxValue,
                OldSpeed = agent.speed, OldAcceleration = agent.acceleration, OldTurn = agent.angularSpeed };
            if (engine != null)
            {
                c.Engine = go.AddComponent<AudioSource>(); c.Engine.clip = engine; c.Engine.loop = true; c.Engine.spatialBlend = 1f;
                c.Engine.rolloffMode = AudioRolloffMode.Linear; c.Engine.maxDistance = 150f; c.Engine.Play();
            }
            cars[agent] = c;
        }

        private void StopCar(Car c)
        {
            if (c.Engine != null) Destroy(c.Engine);
            if (c.Agent == null) return;
            c.Agent.speed = c.OldSpeed; c.Agent.acceleration = c.OldAcceleration; c.Agent.angularSpeed = c.OldTurn;
            cars.Remove(c.Agent);
        }

        // runs after the game's FixedUpdate, so these values win over the character's own AI
        private void FixedUpdate()
        {
            if (cars.Count == 0) return;
            foreach (var c in new List<Car>(cars.Values))
            {
                if (c.Agent == null) { cars.Remove(c.Agent); continue; }
                if (Time.time > c.Until) { StopCar(c); continue; }
                if (!c.Agent.isOnNavMesh) continue;
                c.Agent.speed = c.Speed; c.Agent.acceleration = c.Acceleration; c.Agent.angularSpeed = c.Turn;
                var target = EntityId.Find(c.Target);
                if (target != null) c.Agent.SetDestination(target.transform.position);
                float now = c.Agent.velocity.magnitude;
                if (c.LastSpeed > c.Speed * 0.6f && now < c.LastSpeed * 0.4f)
                    EventBus.Publish(new GameEvent(GameEvents.Signal, c.Id, args: new Dictionary<string, object> { { "param", WallBump } }));
                c.LastSpeed = now;
                if (c.Engine != null) c.Engine.pitch = Mathf.Lerp(0.8f, 1.6f, now / c.Speed);
            }
        }

        // ------------------------------------------------------------- bars and buttons
        public void ShowBar(string id, string variable, float max, float x, float y, string hex)
        {
            Hide(id);
            if (bars.Count >= MaxImages) return;
            var root = Child("Bar_" + id, typeof(RectTransform), typeof(Image));
            root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.7f); root.GetComponent<Image>().raycastTarget = false;
            root.anchorMin = root.anchorMax = new Vector2(Mathf.Clamp01(x), Mathf.Clamp01(y)); root.sizeDelta = new Vector2(320, 30);
            var fill = (RectTransform)new GameObject("Fill", typeof(RectTransform), typeof(Image)).transform;
            fill.SetParent(root, false); fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = new Vector2(3, 3); fill.offsetMax = new Vector2(-3, -3);
            fill.GetComponent<Image>().color = ParseColor(hex, Color.red); fill.GetComponent<Image>().raycastTarget = false;
            bars[id] = new Bar { Root = root, Fill = fill, Variable = variable, Max = max > 0f ? max : 100f };
        }

        /// <summary>A touch/click button that counts as pressing a key.</summary>
        public void ShowButton(string id, string key, float x, float y, Action<string> press)
        {
            Hide(id);
            if (images.Count >= MaxImages) return;
            var rt = Child("Button_" + id, typeof(RectTransform), typeof(Image), typeof(Button));
            rt.anchorMin = rt.anchorMax = new Vector2(Mathf.Clamp01(x), Mathf.Clamp01(y)); rt.sizeDelta = new Vector2(120, 120);
            rt.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.35f);
            rt.GetComponent<Button>().onClick.AddListener(() => press(key));
            var label = new GameObject("Label", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(rt, false);
            var t = label.GetComponent<Text>(); t.text = id; t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize = 28;
            t.alignment = TextAnchor.MiddleCenter; t.color = Color.black; t.raycastTarget = false;
            var canvasGo = HudRoot().gameObject;
            if (canvasGo.GetComponent<GraphicRaycaster>() == null) canvasGo.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null) new GameObject("ModEventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform, false);
            images[id] = rt.gameObject;
        }

        // ------------------------------------------------------------- custom items
        public void GiveItem(string name, string folder, string icon, bool consumable)
        {
            var gc = FindFirstObjectByType<GameControllerScript>(); var tex = Load(folder, icon);
            if (gc != null && tex != null) gc.CollectItem(gc.RegisterModItem(name, tex, consumable));
        }

        public void PlacePickup(string name, string folder, string icon, bool consumable, Vector3 position)
        {
            var tex = Load(folder, icon);
            if (tex == null || pickups.Count >= MaxShots) return;
            var go = new GameObject("ModPickup", typeof(SpriteRenderer));
            go.transform.SetParent(transform, false); go.transform.position = position;
            go.GetComponent<SpriteRenderer>().sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.height / 2.5f);
            pickups.Add(new Pickup { T = go.transform, Name = name, Icon = tex, Consumable = consumable });
        }

        // ------------------------------------------------------------- cutscene
        public void PlayCutscene(string folder, string[] frames, AudioClip sound, float perFrame, bool pause)
        {
            EndCutscene(false);
            var c = new Cutscene { PerFrame = perFrame > 0f ? perFrame : 1f, Pause = pause, OldTimeScale = Time.timeScale };
            foreach (var f in frames ?? new string[0]) { var t = Load(folder, f); if (t != null) c.Frames.Add(t); }
            if (c.Frames.Count == 0) return;
            var rt = Child("Cutscene", typeof(RectTransform), typeof(RawImage));
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            c.Screen = rt.GetComponent<RawImage>(); c.Screen.texture = c.Frames[0];
            if (sound != null) { c.Audio = gameObject.AddComponent<AudioSource>(); c.Audio.clip = sound; c.Audio.ignoreListenerPause = true; c.Audio.Play(); }
            if (pause) Time.timeScale = 0f;
            cutscene = c;
        }

        private void EndCutscene(bool announce)
        {
            var c = cutscene; if (c == null) return;
            cutscene = null;
            if (c.Pause) Time.timeScale = c.OldTimeScale;
            if (c.Screen != null) Destroy(c.Screen.gameObject);
            if (c.Audio != null) Destroy(c.Audio);
            if (announce) EventBus.Publish(new GameEvent(GameEvents.Signal, args: new Dictionary<string, object> { { "param", CutsceneEnded } }));
        }

        // ------------------------------------------------------------- screen shaders
        public void ScreenEffect(string effect, float strength, float seconds, string hex)
        {
            var cam = Camera.main; if (cam == null) return;
            var fx = cam.GetComponent<ModCameraFx>(); if (fx == null) fx = cam.gameObject.AddComponent<ModCameraFx>();
            fx.Set(effect, strength, seconds, ParseColor(hex, Color.white));
        }

        private void ExtraUpdate()
        {
            float now = Time.time;
            if (cutscene != null)
            {
                cutscene.Elapsed += Time.unscaledDeltaTime;
                int frame = Mathf.FloorToInt(cutscene.Elapsed / cutscene.PerFrame);
                if (frame >= cutscene.Frames.Count || Input.GetKeyDown(KeyCode.Return)) EndCutscene(true);
                else cutscene.Screen.texture = cutscene.Frames[frame];
            }
            foreach (var b in bars.Values)
                if (b.Fill != null) b.Fill.anchorMax = new Vector2(Mathf.Clamp01((Vars != null && Vars.TryGetValue(b.Variable ?? "", out var v) ? v : 0f) / b.Max), 1f);
            foreach (var key in new List<GameObject>(jumps.Keys))
            {
                var j = jumps[key];
                float k = (now - j.Start) / j.Seconds;
                float y = k < 1f ? Mathf.Sin(k * Mathf.PI) * j.Height : 0f;
                if (j.Player != null) j.Player.height = j.Base + y;
                else if (j.Sprite != null) j.Sprite.localPosition = j.SpriteBase + Vector3.up * y;
                if (k >= 1f) jumps.Remove(key);
            }
            var player = EntityId.Find(LogicSchema.PlayerId);
            var cam = Camera.main;
            for (int i = pickups.Count - 1; i >= 0; i--)
            {
                var p = pickups[i];
                if (cam != null) p.T.rotation = cam.transform.rotation;
                if (player == null) continue;
                var d = player.transform.position - p.T.position; d.y = 0f;
                if (d.sqrMagnitude > 16f) continue;
                var gc = FindFirstObjectByType<GameControllerScript>(); if (gc == null) continue;
                gc.CollectItem(gc.RegisterModItem(p.Name, p.Icon, p.Consumable));
                Destroy(p.T.gameObject); pickups.RemoveAt(i);
            }
        }
    }
}
