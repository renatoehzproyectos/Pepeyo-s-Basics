using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pepeyo.Modding.UI
{
    /// <summary>
    /// The GAME page: change anything in the game with tiles. Pick a group (player, game rules, characters, screen, world, sound, doors and items),
    /// then the thing, then a setting. Every changed setting shows a check; tap it again to change it or to go back to the original.
    /// </summary>
    public partial class ModCreatorUI
    {
        private string tkGroup, tkTarget;

        private static string Cut(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length <= n ? s : s.Substring(0, n - 1) + "..";

        private static readonly string[][] Palette =
        {
            new[] { "Red", "#FF0000" }, new[] { "Orange", "#FF8000" }, new[] { "Yellow", "#FFE000" }, new[] { "Green", "#20C020" }, new[] { "Cyan", "#00D0FF" },
            new[] { "Blue", "#2040FF" }, new[] { "Purple", "#8020D0" }, new[] { "Pink", "#FF60C0" }, new[] { "White", "#FFFFFF" }, new[] { "Light grey", "#C0C0C0" },
            new[] { "Dark grey", "#404040" }, new[] { "Black", "#000000" }, new[] { "Brown", "#804020" }, new[] { "See-through", "#FFFFFF00" },
        };
        private static readonly Dictionary<string, Sprite> swatches = new Dictionary<string, Sprite>();

        private static Sprite Swatch(string hex)
        {
            if (swatches.TryGetValue(hex, out var s) && s != null) return s;
            ColorUtility.TryParseHtmlString(hex, out var c);
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false); var px = new Color[64];
            for (int i = 0; i < 64; i++) px[i] = c; tex.SetPixels(px); tex.Apply();
            return swatches[hex] = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8f);
        }

        private static string GroupOf(string target)
        {
            var t = TweakCatalog.Find(target); return t != null ? t.group : "things";
        }

        private Sprite TargetIcon(TweakTargetInfo t) =>
            (t.group == "characters" ? VisualKit.StudioIcon(t.label.Split(' ')[0]) : null) ?? VisualKit.Glyph(TweakCatalog.GroupIcon(t.group));

        private static string MemberGlyph(TweakMember mem)
        {
            string n = (mem.Name + " " + mem.Label).ToLowerInvariant();
            if (mem.Kind == TweakKind.Color) return "picture";
            if (mem.Kind == TweakKind.Bool) return "check";
            if (mem.Kind == TweakKind.String) return "text";
            if (mem.Kind == TweakKind.Vector2 || mem.Kind == TweakKind.Vector3) return "arrow_r";
            if (n.Contains("speed") || n.Contains("stamina") || n.Contains("accel") || n.Contains("run") || n.Contains("walk")) return "bolt";
            if (n.Contains("volume") || n.Contains("pitch") || n.Contains("sound") || n.Contains("hear")) return "speaker";
            if (n.Contains("notebook")) return "notebook";
            if (n.Contains("door")) return "door";
            return "gear";
        }

        private void VisGame(Transform l)
        {
            var tw = (m.tweaks ?? new TweakOverride[0]).ToList();
            if (tkTarget != null)
            {
                var t = TweakCatalog.Find(tkTarget);
                if (t != null) { GameTarget(l, t, tw); return; }
                tkTarget = null;
            }
            if (tkGroup == null)
            {
                Heading(l, "What do you want to change?");
                var g = VisualKit.Grid(l, 150f, 140f);
                foreach (var grp in TweakCatalog.Groups)
                {
                    var gg = grp; int n = tw.Count(x => GroupOf(x.target) == gg);
                    VisualKit.Tile(g, skin.font, VisualKit.Glyph(TweakCatalog.GroupIcon(gg)), TweakCatalog.GroupName(gg), n > 0 ? "s" : "n", () => { tkGroup = gg; Rebuild(); }, n > 0 ? VisualKit.Glyph("check") : null, 15);
                }
                if (tw.Count > 0)
                    Tile(g, "undo", delArm == "tkall" ? "TAP AGAIN" : "UNDO ALL (" + tw.Count + ")", delArm == "tkall" ? "s" : "n", () =>
                    {
                        if (delArm != "tkall") { delArm = "tkall"; Say("Tap again to put the whole game back to normal."); Rebuild(); return; }
                        delArm = null; m.tweaks = new TweakOverride[0]; Commit("Everything is back to normal.");
                    }, null, 15);
                Line(l, "Pick a group, then the thing, then the setting. Changed settings show a check.", null);
                return;
            }
            if (tkGroup == "screen") { VisScreen(l); return; }
            Heading(l, TweakCatalog.GroupName(tkGroup));
            var tg = VisualKit.Grid(l, 140f, 130f);
            Tile(tg, "arrow_l", "ALL GROUPS", "b", () => { tkGroup = null; Rebuild(); }, null, 15);
            foreach (var t in TweakCatalog.Targets.Where(x => x.group == tkGroup))
            {
                var tt = t; int n = tw.Count(x => x.target == tt.id);
                VisualKit.Tile(tg, skin.font, TargetIcon(t), Cut(t.label, 18), n > 0 ? "s" : "n", () => { tkTarget = tt.id; Rebuild(); }, n > 0 ? VisualKit.Glyph("check") : null, 14);
            }
        }

        private void GameTarget(Transform l, TweakTargetInfo t, List<TweakOverride> tw)
        {
            Heading(l, t.label);
            var top = VisualKit.Grid(l, 130f, 120f);
            Tile(top, "arrow_l", "BACK", "b", () => { tkTarget = null; delArm = null; Rebuild(); }, null, 16);
            int mine = tw.Count(x => x.target == t.id);
            if (mine > 0) Tile(top, "undo", delArm == "tk" + t.id ? "TAP AGAIN" : "RESET THIS (" + mine + ")", delArm == "tk" + t.id ? "s" : "n", () =>
            {
                if (delArm != "tk" + t.id) { delArm = "tk" + t.id; Say("Tap again to undo every change on " + t.label + "."); Rebuild(); return; }
                delArm = null; m.tweaks = tw.Where(x => x.target != t.id).ToArray(); Commit("Back to normal.");
            }, null, 14);

            var comps = new List<string> { "GameObject" };
            foreach (var c in t.comps ?? new string[0]) if (!comps.Contains(c) && TweakEngine.MembersOf(c).Count > 0) comps.Add(c);
            foreach (var comp in comps)
            {
                var members = TweakEngine.MembersOf(comp); if (members.Count == 0) continue;
                Heading(l, comp == "GameObject" ? "Show or hide" : comp == "RenderSettings" ? "Fog and light" : TweakEngine.Pretty(comp.Replace("Script", "").Replace("TMP_Text", "Text")));
                var g = VisualKit.Grid(l, 130f, 120f);
                foreach (var mem in members)
                {
                    var mm = mem; var cur = tw.FirstOrDefault(x => x.target == t.id && x.component == comp && x.member == mem.Name); string cc = comp;
                    VisualKit.Tile(g, skin.font, mem.Kind == TweakKind.Color && cur != null ? Swatch(cur.value) : VisualKit.Glyph(MemberGlyph(mem)),
                        Cut(mem.Label, 16) + "\n" + (cur != null ? Cut(cur.value, 12) : "original"), cur != null ? "s" : "n", () => EditTweak(t, cc, mm, cur), null, 13);
                }
            }
        }

        private void SetTweak(string target, string comp, string member, string value)
        {
            var list = (m.tweaks ?? new TweakOverride[0]).Where(x => !(x.target == target && x.component == comp && x.member == member)).ToList();
            if (value != null) list.Add(new TweakOverride { target = target, component = comp, member = member, value = value });
            m.tweaks = list.ToArray(); Commit();
        }

        private void EditTweak(TweakTargetInfo t, string comp, TweakMember mem, TweakOverride cur)
        {
            string id = t.id, orig = t.DefaultOf(comp, mem.Name), label = mem.Label; Action reset = () => SetTweak(id, comp, mem.Name, null);
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            switch (mem.Kind)
            {
                case TweakKind.Bool:
                    Pick(label, new[] { "true", "false", "original" }, s => s == "true" ? "YES / ON" : s == "false" ? "NO / OFF" : "ORIGINAL (undo)",
                        s => SetTweak(id, comp, mem.Name, s == "original" ? null : s), s => VisualKit.Glyph(s == "true" ? "check" : s == "false" ? "trash" : "undo"));
                    return;
                case TweakKind.Float:
                case TweakKind.Int:
                    {
                        float o = 0f; bool hasO = orig != null && float.TryParse(orig, System.Globalization.NumberStyles.Float, ci, out o);
                        float v = cur != null ? Num(cur.value, o) : o; var (mn, mx) = SensibleRange(hasO ? o : v, mem.Min, mem.Max);
                        mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v); bool whole = mem.Kind == TweakKind.Int;
                        NumberSheet(label, v, mn, mx, whole, orig, x => SetTweak(id, comp, mem.Name, whole ? Mathf.RoundToInt(x).ToString(ci) : TweakEngine.Format(x)), reset);
                        return;
                    }
                case TweakKind.Color:
                    {
                        Color start = Color.white; var src = cur?.value ?? orig; if (src != null) ColorUtility.TryParseHtmlString(src, out start);
                        ColorSheet(label, start, src != null, c => SetTweak(id, comp, mem.Name, "#" + ColorUtility.ToHtmlStringRGBA(c)), reset);
                        return;
                    }
                case TweakKind.Vector2:
                case TweakKind.Vector3:
                    {
                        int n = mem.Kind == TweakKind.Vector2 ? 2 : 3; var axes = new[] { "X", "Y", "Z" }.Take(n).ToArray();
                        float[] start = new float[n], refs = new float[n];
                        var oa = (orig ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries); var ca = (cur?.value ?? orig ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        for (int i = 0; i < n; i++) { start[i] = i < ca.Length ? Num(ca[i], 0f) : 0f; refs[i] = i < oa.Length ? Num(oa[i], 0f) : start[i]; }
                        VectorSheet(label, axes, start, refs, mem.Min, mem.Max, orig, v => SetTweak(id, comp, mem.Name, string.Join(", ", v.Select(x => F(x)))), reset);
                        return;
                    }
                default:
                    Ask(label + ": type the text. Empty = back to original.", cur?.value ?? orig ?? "", v => ApplyTyped(id, comp, mem, v));
                    return;
            }
        }

        private void ApplyTyped(string id, string comp, TweakMember mem, string v)
        {
            if (string.IsNullOrWhiteSpace(v) && mem.Kind != TweakKind.String) { SetTweak(id, comp, mem.Name, null); return; }
            if (mem.Kind == TweakKind.String && string.IsNullOrEmpty(v)) { SetTweak(id, comp, mem.Name, null); return; }
            if (!TweakEngine.TryParse(mem, v, out var parsed)) { Say("That doesn't look right. Try again."); return; }
            SetTweak(id, comp, mem.Name, TweakEngine.Format(parsed));
        }
    }
}
