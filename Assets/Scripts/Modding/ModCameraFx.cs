using System.Collections.Generic;
using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>Full-screen shader effects (built-in render pipeline). Added to the main camera on demand.</summary>
    public class ModCameraFx : MonoBehaviour
    {
        public static readonly string[] Effects = { "grayscale", "invert", "glitch", "bloom", "posterize", "pixelate", "tint" };
        private static readonly string[] Props = { "_Gray", "_Invert", "_Glitch", "_Bloom", "_Poster", "_Pixel" };
        private struct State { public float Strength, Until; public Color Color; }
        private readonly Dictionary<string, State> active = new Dictionary<string, State>();
        private Material material;

        public void Set(string effect, float strength, float seconds, Color color)
        {
            if (strength <= 0f) active.Remove(effect);
            else active[effect] = new State { Strength = strength, Until = seconds > 0f ? Time.time + seconds : float.MaxValue, Color = color };
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (material == null)
            {
                var shader = Resources.Load<Shader>("ModScreenFx");
                if (shader == null || !shader.isSupported) { Graphics.Blit(source, destination); return; }
                material = new Material(shader);
            }
            for (int i = 0; i < Effects.Length; i++)
            {
                bool on = active.TryGetValue(Effects[i], out var s) && Time.time < s.Until;
                if (i < Props.Length) material.SetFloat(Props[i], on ? s.Strength : 0f);
                else material.SetColor("_Tint", on ? new Color(s.Color.r, s.Color.g, s.Color.b, Mathf.Clamp01(s.Strength)) : Color.clear);
            }
            Graphics.Blit(source, destination, material);
        }

        private void OnDestroy() { if (material != null) Destroy(material); }
    }
}
