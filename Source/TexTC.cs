using UnityEngine;
using Verse;

namespace TenseiColonists;

[StaticConstructorOnStartup]
internal static class TexTC
{
	public static readonly Texture2D Lock = ContentFinder<Texture2D>.Get("UI/Overlays/LockedMonochrome");
	public static readonly Texture2D Delete = ContentFinder<Texture2D>.Get("UI/Buttons/Delete");
	public static readonly Texture2D Warning = ContentFinder<Texture2D>.Get("UI/Widgets/Warning", reportFailure: false) ?? BaseContent.BadTex;

	public static readonly Color LockOn = Color.white;
	public static readonly Color LockHover = new Color(0.95f, 0.906f, 0f);
	public static readonly Color LockOff = new Color(0.35f, 0.35f, 0.35f);
	public static readonly Color Waiting = new Color(0.55f, 0.9f, 0.55f);
	public static readonly Color InWorld = new Color(0.95f, 0.85f, 0.4f);
	public static readonly Color Arrived = new Color(0.9f, 0.5f, 0.45f);
	public static readonly Color Offered = new Color(0.5f, 0.75f, 1f);
	public static readonly Color GroupHeader = new Color(0.95f, 0.85f, 0.55f);
	public static readonly Color Muted = new Color(0.6f, 0.6f, 0.6f);
	public static readonly Color WarnText = new Color(1f, 0.7f, 0.35f);
}
