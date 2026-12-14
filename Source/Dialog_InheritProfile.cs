using UnityEngine;
using Verse;

namespace TenseiColonists;

// Edits the inheritance settings of one saved colonist. Saving turns them into that colonist's own profile.
public class Dialog_InheritProfile : Window
{
	private readonly SoulInfo soul;

	private readonly InheritProfile working;

	private Vector2 scroll;

	public override Vector2 InitialSize => new Vector2(480f, 700f);

	public Dialog_InheritProfile(SoulInfo soul)
	{
		this.soul = soul;
		working = TenseiMod.Settings.ProfileFor(soul.soulId).Copy();
		doCloseX = true;
		forcePause = true;
		absorbInputAroundWindow = true;
	}

	public override void DoWindowContents(Rect inRect)
	{
		Rect outRect = new Rect(inRect.x, inRect.y, inRect.width, inRect.height - 40f);
		Rect view = new Rect(0f, 0f, outRect.width - 16f, 900f);
		Widgets.BeginScrollView(outRect, ref scroll, view);
		Listing_Standard l = new Listing_Standard();
		l.Begin(view);
		Text.Font = GameFont.Medium;
		l.Label("TC_InheritFor_Title".Translate(soul.DisplayName));
		Text.Font = GameFont.Tiny;
		GUI.color = TexTC.Muted;
		l.Label("TC_InheritFor_Desc".Translate());
		GUI.color = Color.white;
		Text.Font = GameFont.Small;
		l.GapLine();
		SettingsWindow.DrawProfile(l, working);
		l.End();
		Widgets.EndScrollView();
		Rect save = new Rect(inRect.x, inRect.yMax - 32f, inRect.width / 2f - 4f, 32f);
		Rect shared = new Rect(inRect.center.x + 4f, inRect.yMax - 32f, inRect.width / 2f - 4f, 32f);
		if (Widgets.ButtonText(save, "TC_SaveOwn".Translate()))
		{
			TenseiMod.Settings.Overrides[soul.soulId] = working;
			TenseiMod.Settings.Write();
			Close();
		}
		if (Widgets.ButtonText(shared, "TC_UseShared".Translate()))
		{
			TenseiMod.Settings.Overrides.Remove(soul.soulId);
			TenseiMod.Settings.Write();
			Close();
		}
	}
}
