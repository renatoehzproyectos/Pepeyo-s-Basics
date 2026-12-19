using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>Turns any Sprite (even from a non-readable texture or atlas) into PNG bytes, at runtime.</summary>
    public static class SpriteExport
    {
        public static byte[] ToPng(Sprite sprite)
        {
            if (sprite == null) return null;
            var src = sprite.texture; var r = sprite.textureRect;
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var tex = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0);
                tex.Apply();
                var png = tex.EncodeToPNG();
                Object.Destroy(tex);
                return png;
            }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
        }
    }
}
