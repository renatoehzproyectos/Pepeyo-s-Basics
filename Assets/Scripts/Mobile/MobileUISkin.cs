using UnityEngine;

/// <summary>
/// Points at the game's ORIGINAL UI art (Texture2D/HudTextures/MobileSprites, Stick.png) and its
/// own font (Font/COMIC.ttf). Nothing is duplicated: the asset Resources/MobileUISkin.asset only
/// references the existing files by GUID, and the touch HUD draws with them.
/// </summary>
public class MobileUISkin : ScriptableObject
{
    public Texture2D ring;          // OutlineCircleSolid01_Pixely - button rings / joystick base
    public Texture2D knob;          // MenuTextures/OptionsTextures/Stick - joystick knob
    public Texture2D iconInteract;  // CursorSprite2D (hand)
    public Texture2D iconItem;      // ItemButton ("ITEM")
    public Texture2D iconRun;       // RunSprite
    public Texture2D iconLookBack;  // Mirror
    public Texture2D iconPause;     // Pause
    public Font font;               // COMIC.ttf (same font the game UI uses)
}
