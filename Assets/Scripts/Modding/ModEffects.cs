using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using Pepeyo.Modding.UI;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Generic presentation and movement effects used by rule actions. One object per scene (destroyed with it).
    /// Runs after the game scripts so it can add on top of camera, billboard and NPC movement.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public partial class ModEffects : MonoBehaviour
    {
        private class Hud { public Text Text; public string Template; }
        private class Tween { public Transform T; public string Kind; public float Value, Start, Seconds, Period; public bool Loop; public Vector3 BaseScale, LastScale, BasePos, LastPos; public Quaternion BaseRot, LastRot; }
        private class Push { public GameObject Go; public Vector3 Velocity; public float Until; }
        private class Shot { public Transform T; public Vector3 Velocity; public float Until, Fps, Age; public int Bounces; public string Tag, Owner; public Sprite[] Frames; }

        private static ModEffects inst;
        public static ModEffects Instance
        {
            get
            {
                if (inst == null) inst = new GameObject("ModEffects").AddComponent<ModEffects>();
                return inst;
            }
        }

        public Dictionary<string, float> Vars;
        private readonly Dictionary<string, Hud> huds = new Dictionary<string, Hud>();
        private readonly Dictionary<string, GameObject> images = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, float> imageUntil = new Dictionary<string, float>();
        private readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private readonly List<Tween> tweens = new List<Tween>();
        private readonly List<Push> pushes = new List<Push>();
        private readonly Dictionary<NavMeshAgent, float> frozen = new Dictionary<NavMeshAgent, float>();
        private readonly List<Shot> shots = new List<Shot>();
        private Transform canvas;
        private Image flash; private float flashStart, flashSeconds;
        private float shakeStrength, shakeUntil, shakeSeconds;
        private float fovTarget, fovUntil, fovApplied;
        private AudioSource music;
        public const int MaxShots = 32, MaxImages = 32, MaxTweens = 64;

        private void OnDestroy() { EndCutscene(false); foreach (var t in textures.Values) if (t != null) Destroy(t); if (inst == this) inst = null; }

        // ------------------------------------------------------------- screen
        private Transform HudRoot()
        {
            if (canvas != null) return canvas;
            var go = new GameObject("ModHud", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 3900;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1280, 720); s.matchWidthOrHeight = 0.5f;
            return canvas = go.transform;
        }

        private RectTransform Child(string name, params Type[] types)
        {
            var go = new GameObject(name, types);
            go.transform.SetParent(HudRoot(), false);
            return (RectTransform)go.transform;
        }

        /// <summary>Permanent text. {name} is replaced by the variable's value every frame.</summary>
        public void ShowText(string id, string template, float x, float y)
        {
            if (!huds.TryGetValue(id, out var h))
            {
                if (huds.Count >= MaxImages) return;
                var rt = Child("Text_" + id, typeof(RectTransform), typeof(Text), typeof(Outline));
                var t = rt.GetComponent<Text>();
                var skin = ModUISkin.Load();
                t.font = skin != null && skin.font != null ? skin.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                t.fontSize = 32; t.color = Color.white; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                rt.GetComponent<Outline>().effectColor = Color.black;
                huds[id] = h = new Hud { Text = t };
            }
            var r = h.Text.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(Mathf.Clamp01(x), Mathf.Clamp01(y)); r.anchoredPosition = Vector2.zero;
            h.Template = template ?? "";
        }

        public void ShowImage(string id, string folder, string file, float x, float y, float height, float seconds)
        {
            var tex = Load(folder, file); if (tex == null) return;
            Hide(id);
            if (images.Count >= MaxImages) return;
            var rt = Child("Image_" + id, typeof(RectTransform), typeof(RawImage));
            var img = rt.GetComponent<RawImage>(); img.texture = tex; img.raycastTarget = false;
            rt.anchorMin = rt.anchorMax = new Vector2(Mathf.Clamp01(x), Mathf.Clamp01(y));
            float h = 720f * (height > 0f ? height : 0.25f);
            rt.sizeDelta = new Vector2(h * tex.width / tex.height, h);
            images[id] = rt.gameObject;
            if (seconds > 0f) imageUntil[id] = Time.time + seconds;
        }

        public void Hide(string id)
        {
            if (images.TryGetValue(id, out var g)) { if (g != null) Destroy(g); images.Remove(id); imageUntil.Remove(id); }
            if (bars.TryGetValue(id, out var bar)) { if (bar.Root != null) Destroy(bar.Root.gameObject); bars.Remove(id); }
            if (huds.TryGetValue(id, out var h)) { if (h.Text != null) Destroy(h.Text.gameObject); huds.Remove(id); }
        }

        public void Flash(string hex, float seconds)
        {
            if (flash == null)
            {
                var rt = Child("Flash", typeof(RectTransform), typeof(Image));
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                flash = rt.GetComponent<Image>(); flash.raycastTarget = false;
            }
            flash.color = ParseColor(hex, Color.white); flash.enabled = true;
            flashStart = Time.time; flashSeconds = seconds > 0f ? seconds : 0.4f;
        }

        // ------------------------------------------------------------- camera / world / audio
        public void Shake(float strength, float seconds)
        {
            shakeStrength = strength; shakeSeconds = seconds > 0f ? seconds : 0.5f; shakeUntil = Time.time + shakeSeconds;
        }

        public void Zoom(float degrees, float seconds) { fovTarget = Mathf.Clamp(degrees, -50f, 80f); fovUntil = seconds > 0f ? Time.time + seconds : float.MaxValue; }

        public void Fog(string hex, float density)
        {
            if (hex == "off") { RenderSettings.fog = false; return; }
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = ParseColor(hex, Color.gray);
            RenderSettings.fogDensity = density > 0f ? density : 0.03f;
        }

        public void Music(AudioClip clip, float volume)
        {
            if (music == null) { music = gameObject.AddComponent<AudioSource>(); music.loop = true; music.spatialBlend = 0f; music.playOnAwake = false; }
            music.Stop(); music.clip = clip; music.volume = volume > 0f ? Mathf.Clamp01(volume) : 1f;
            if (clip != null) music.Play();
        }

        // ------------------------------------------------------------- entities
        public void AddTween(GameObject go, string kind, float value, float seconds, float period, bool loop)
        {
            var sr = go.GetComponentInChildren<SpriteRenderer>(true);
            var t = sr != null ? sr.transform : go.transform;
            tweens.RemoveAll(w => { if (w.T != t || w.Kind != kind) return false; Restore(w); return true; });
            if (value == 0f || tweens.Count >= MaxTweens) return;
            tweens.Add(new Tween { T = t, Kind = kind, Value = value, Start = Time.time, Seconds = seconds, Period = period > 0f ? period : 0.25f, Loop = loop, BaseScale = t.localScale, LastScale = t.localScale, BasePos = t.localPosition, LastPos = t.localPosition, BaseRot = t.localRotation, LastRot = t.localRotation });
        }

        private static void Restore(Tween w)
        {
            if (w.T == null) return;
            if (w.Kind == "scale") w.T.localScale = w.BaseScale;
            else if (w.Kind == "bob") w.T.localPosition = w.BasePos;
            else w.T.localRotation = w.BaseRot;
        }

        public void AddPush(GameObject go, Vector3 direction, float distance, float seconds)
        {
            direction.y = 0f; if (direction.sqrMagnitude < 0.001f || distance == 0f) return;
            seconds = Mathf.Clamp(seconds > 0f ? seconds : 0.25f, 0.05f, 5f);
            pushes.RemoveAll(p => p.Go == go);
            pushes.Add(new Push { Go = go, Velocity = direction.normalized * (distance / seconds), Until = Time.time + seconds });
        }

        public void Freeze(GameObject go, float seconds)
        {
            var agent = go.GetComponent<NavMeshAgent>(); if (agent == null) return;
            frozen[agent] = Time.time + (seconds > 0f ? seconds : 2f);
        }

        public void Shoot(string folder, string file, string[] more, string owner, Vector3 from, Vector3 direction, float speed, string tag, int bounces, float fps)
        {
            var tex = Load(folder, file);
            if (tex == null || shots.Count >= MaxShots || direction.sqrMagnitude < 0.001f) return;
            var go = new GameObject("ModProjectile", typeof(SpriteRenderer));
            go.transform.SetParent(transform, false); go.transform.position = from;
            var frames = new List<Sprite> { MakeSprite(tex) };
            foreach (var f in more ?? new string[0]) { var t = Load(folder, f); if (t != null) frames.Add(MakeSprite(t)); }
            go.GetComponent<SpriteRenderer>().sprite = frames[0];
            shots.Add(new Shot { Frames = frames.ToArray(), Fps = fps > 0f ? fps : 12f, Bounces = Mathf.Clamp(bounces, 0, 20), T = go.transform, Velocity = direction.normalized * (speed > 0f ? speed : 30f), Until = Time.time + 6f, Tag = tag ?? "", Owner = owner });
        }

        private static Sprite MakeSprite(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.height / 3f);

        // ------------------------------------------------------------- frame
        private void Update()
        {
            float now = Time.time;
            ExtraUpdate();
            foreach (var h in huds.Values)
                if (h.Text != null) h.Text.text = Regex.Replace(h.Template, @"\{(\w+)\}", m => Vars != null && Vars.TryGetValue(m.Groups[1].Value, out var v) ? v.ToString("0.##") : "0");
            if (imageUntil.Count > 0)
                foreach (var id in new List<string>(imageUntil.Keys)) if (now > imageUntil[id]) Hide(id);
            if (flash != null && flash.enabled)
            {
                float k = (now - flashStart) / flashSeconds;
                var c = flash.color; c.a = Mathf.Clamp01(1f - k); flash.color = c;
                if (k >= 1f) flash.enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0f) return;
            float now = Time.time;
            MoveCamera(now);

            for (int i = tweens.Count - 1; i >= 0; i--)
            {
                var w = tweens[i];
                if (w.T == null) { tweens.RemoveAt(i); continue; }
                if (w.Seconds > 0f && now - w.Start > w.Seconds) { Restore(w); tweens.RemoveAt(i); continue; }
                float a = now - w.Start;
                // if another script rewrote the value this frame it becomes the new base, otherwise keep the old base
                if (w.Kind == "scale")
                {
                    if (w.T.localScale != w.LastScale) w.BaseScale = w.T.localScale;
                    w.T.localScale = w.LastScale = w.BaseScale * Mathf.Lerp(1f, w.Value, Mathf.SmoothStep(0f, 1f, w.Loop ? Mathf.PingPong(a / w.Period, 1f) : a / w.Period));
                }
                else if (w.Kind == "bob")
                {
                    if (w.T.localPosition != w.LastPos) w.BasePos = w.T.localPosition;
                    w.T.localPosition = w.LastPos = w.BasePos + Vector3.up * Mathf.Abs(Mathf.Sin(a * Mathf.PI / (w.Period * 2f))) * w.Value;
                }
                else
                {
                    if (w.T.localRotation != w.LastRot) w.BaseRot = w.T.localRotation;
                    w.T.localRotation = w.BaseRot * Quaternion.Euler(0f, 0f, a * w.Value); w.LastRot = w.T.localRotation;
                }
            }

            for (int i = pushes.Count - 1; i >= 0; i--)
            {
                var p = pushes[i];
                if (p.Go == null || now > p.Until) { pushes.RemoveAt(i); continue; }
                var step = p.Velocity * Time.deltaTime;
                var cc = p.Go.GetComponent<CharacterController>(); var agent = p.Go.GetComponent<NavMeshAgent>();
                if (cc != null) cc.Move(step);
                else if (agent != null && agent.isOnNavMesh) agent.Move(step);
                else p.Go.transform.position += step;
            }

            if (frozen.Count > 0)
                foreach (var agent in new List<NavMeshAgent>(frozen.Keys))
                {
                    if (agent == null) { frozen.Remove(agent); continue; }
                    bool done = now > frozen[agent];
                    if (agent.isOnNavMesh) { agent.isStopped = !done; if (!done) agent.velocity = Vector3.zero; }
                    if (done) frozen.Remove(agent);
                }

            MoveShots(now);
        }

        private void MoveCamera(float now)
        {
            var cam = Camera.main; if (cam == null) return;
            if (now < shakeUntil)
                cam.transform.position += UnityEngine.Random.insideUnitSphere * shakeStrength * ((shakeUntil - now) / shakeSeconds);
            float want = now < fovUntil ? fovTarget : 0f;
            float next = Mathf.MoveTowards(fovApplied, want, Time.deltaTime * 120f);
            cam.fieldOfView += next - fovApplied; fovApplied = next;
        }

        private void MoveShots(float now)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                var step = s.Velocity * Time.deltaTime;
                bool end = now > s.Until;
                if (!end && Physics.Raycast(s.T.position, step.normalized, out var wall, step.magnitude, ~0, QueryTriggerInteraction.Ignore)
                    && wall.collider.GetComponentInParent<EntityId>() == null)
                {
                    if (s.Bounces-- > 0) { s.Velocity = Vector3.Reflect(s.Velocity, wall.normal); s.Velocity.y = 0f; step = Vector3.zero; }
                    else end = true;
                }
                s.Age += Time.deltaTime;
                s.T.GetComponent<SpriteRenderer>().sprite = s.Frames[Mathf.FloorToInt(s.Age * s.Fps) % s.Frames.Length];
                if (!end)
                {
                    s.T.position += step;
                    foreach (var e in new List<EntityId>(EntityId.All))
                    {
                        if (e == null || !e.IsEntity || e.Id == s.Owner) continue;
                        var d = e.transform.position - s.T.position; d.y = 0f;
                        if (d.sqrMagnitude > 9f) continue;
                        EventBus.Publish(new GameEvent(GameEvents.ProjectileHit, e.Id, e.Kind, s.T.position, new Dictionary<string, object> { { "param", s.Tag } }));
                        end = true; break;
                    }
                }
                var cam = Camera.main; if (cam != null) s.T.rotation = cam.transform.rotation;
                if (end) { Destroy(s.T.gameObject); shots.RemoveAt(i); }
            }
        }

        // ------------------------------------------------------------- helpers
        private static Color ParseColor(string hex, Color fallback) =>
            !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c) ? c : fallback;

        private Texture2D Load(string folder, string file)
        {
            if (string.IsNullOrEmpty(file) || !ModValidator.SafePath(file, ".png")) return null;
            var full = Path.Combine(folder, file);
            if (textures.TryGetValue(full, out var t)) return t;
            if (!File.Exists(full)) return null;
            var bytes = File.ReadAllBytes(full);
            if (ModStore.PngSize(bytes) == null) return null;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.LoadImage(bytes);
            return textures[full] = t;
        }
    }
}
