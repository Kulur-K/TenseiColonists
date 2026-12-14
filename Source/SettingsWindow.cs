using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TenseiColonists;

internal class SettingsWindow
{
	private enum Tab
	{
		Colonists,
		Inherit,
		Arrival
	}

	private Tab tab;

	private readonly ColonistsTab colonists = new ColonistsTab();

	private Vector2 inheritScroll;

	private static TenseiSettings S => TenseiMod.Settings;

	public void OnClosed()
	{
		colonists.OnClosed();
	}

	public void Draw(Rect inRect)
	{
		Rect resetRect = new Rect(inRect.xMax - 160f, inRect.y, 160f, 30f);
		if (Widgets.ButtonText(resetRect, "TC_Reset".Translate()))
		{
			Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("TC_ResetConfirm".Translate(), delegate
			{
				S.ResetToDefaults();
			}, destructive: true));
		}
		TooltipHandler.TipRegion(resetRect, "TC_Reset_Tip".Translate());
		Rect tabArea = new Rect(inRect.x, inRect.y + 34f + TabDrawer.TabHeight, inRect.width, inRect.height - 34f - TabDrawer.TabHeight);
		List<TabRecord> tabs = new List<TabRecord>
		{
			new TabRecord("TC_Tab_Colonists".Translate(), delegate { tab = Tab.Colonists; }, tab == Tab.Colonists),
			new TabRecord("TC_Tab_Inherit".Translate(), delegate { tab = Tab.Inherit; }, tab == Tab.Inherit),
			new TabRecord("TC_Tab_Arrival".Translate(), delegate { tab = Tab.Arrival; }, tab == Tab.Arrival)
		};
		Widgets.DrawMenuSection(tabArea);
		TabDrawer.DrawTabs(tabArea, tabs);
		Rect content = tabArea.ContractedBy(10f);
		switch (tab)
		{
		case Tab.Colonists:
			colonists.Draw(content);
			break;
		case Tab.Inherit:
			DrawInherit(content);
			break;
		case Tab.Arrival:
			DrawArrival(content);
			break;
		}
		Text.Font = GameFont.Small;
		GUI.color = Color.white;
		Text.Anchor = TextAnchor.UpperLeft;
	}

	// ------------------------------------------------------------ inherit tab

	private void DrawInherit(Rect rect)
	{
		Rect view = new Rect(0f, 0f, rect.width - 16f, inheritViewHeight);
		Widgets.BeginScrollView(rect, ref inheritScroll, view);
		Listing_Standard l = new Listing_Standard();
		l.Begin(view);
		// General
		Text.Font = GameFont.Medium;
		l.Label("TC_GeneralHeader".Translate());
		Text.Font = GameFont.Small;
		l.CheckboxLabeled("TC_AgeFollowsBirthDate".Translate(), ref S.AgeFollowsBirthDate, "TC_AgeFollowsBirthDate_Tip".Translate());
		l.CheckboxLabeled("TC_PastLifeMemory".Translate(), ref S.PastLifeMemory, "TC_PastLifeMemory_Tip".Translate());
		l.GapLine();
		// What carries over
		Text.Font = GameFont.Medium;
		l.Label("TC_InheritHeader".Translate());
		Text.Font = GameFont.Tiny;
		GUI.color = TexTC.Muted;
		l.Label("TC_InheritDesc".Translate());
		GUI.color = Color.white;
		Text.Font = GameFont.Small;
		float top = l.CurHeight;
		l.End();
		float colW = (view.width - 24f) / 2f;
		Listing_Standard left = new Listing_Standard();
		left.Begin(new Rect(view.x, top, colW, view.height - top));
		DrawGroups(left, S.Shared, 0, LeftGroupCount);
		float leftH = left.CurHeight;
		left.End();
		Listing_Standard right = new Listing_Standard();
		right.Begin(new Rect(view.x + colW + 24f, top, colW, view.height - top));
		DrawGroups(right, S.Shared, LeftGroupCount, Groups.Length);
		float rightH = right.CurHeight;
		right.End();
		inheritViewHeight = top + Mathf.Max(leftH, rightH) + 12f;
		Widgets.EndScrollView();
	}

	private float inheritViewHeight = 800f;

	// Groups of inheritance switches, in display order. The settings tab shows the first LeftGroupCount on the left.
	private const int LeftGroupCount = 3;

	private static readonly (string group, string[] keys)[] Groups =
	{
		("Name", new[] { "FirstName", "NickName", "LastName", "JobTitle" }),
		("Person", new[] { "Backstory", "Traits", "Appearance" }),
		("Ability", new[] { "Skills", "Passions", "Psychic", "Xenogenes" }),
		("Body", new[] { "Health", "Implants" }),
		("Belongings", new[] { "Gear" }),
		("Relations", new[] { "Romance", "Family" }),
		("Past", new[] { "Memories", "Records", "Title" }),
		("Faith", new[] { "IdeologyMatchPlayer" }),
	};

	// One column (the per-colonist dialog).
	public static void DrawProfile(Listing_Standard l, InheritProfile p)
	{
		DrawGroups(l, p, 0, Groups.Length);
	}

	private static void DrawGroups(Listing_Standard l, InheritProfile p, int from, int to)
	{
		for (int i = from; i < to; i++)
		{
			(string group, string[] keys) = Groups[i];
			if (group == "Faith" && !ModsConfig.IdeologyActive)
			{
				continue;
			}
			if (i > from)
			{
				l.Gap(10f);
			}
			GUI.color = TexTC.GroupHeader;
			l.Label(("TC_InheritGroup_" + group).Translate());
			GUI.color = Color.white;
			l.Indent(12f);
			l.ColumnWidth -= 12f;
			foreach (string key in keys)
			{
				ref bool value = ref Field(p, key);
				Check(l, key, ref value);
			}
			l.ColumnWidth += 12f;
			l.Outdent(12f);
		}
	}

	private static ref bool Field(InheritProfile p, string key)
	{
		switch (key)
		{
			case "FirstName": return ref p.FirstName;
			case "NickName": return ref p.NickName;
			case "LastName": return ref p.LastName;
			case "JobTitle": return ref p.JobTitle;
			case "Backstory": return ref p.Backstory;
			case "Traits": return ref p.Traits;
			case "Appearance": return ref p.Appearance;
			case "Skills": return ref p.Skills;
			case "Passions": return ref p.Passions;
			case "Psychic": return ref p.Psychic;
			case "Xenogenes": return ref p.Xenogenes;
			case "Health": return ref p.Health;
			case "Implants": return ref p.Implants;
			case "Gear": return ref p.Gear;
			case "Romance": return ref p.Romance;
			case "Family": return ref p.Family;
			case "Memories": return ref p.Memories;
			case "Records": return ref p.Records;
			case "Title": return ref p.Title;
			case "IdeologyMatchPlayer": return ref p.IdeologyMatchPlayer;
			default: throw new ArgumentException(key);
		}
	}

	private static void Check(Listing_Standard l, string key, ref bool value)
	{
		l.CheckboxLabeled(("TC_Inherit_" + key).Translate(), ref value, ("TC_Inherit_" + key + "_Tip").Translate());
	}

	// ------------------------------------------------------------ arrival tab

	private void DrawArrival(Rect rect)
	{
		Listing_Standard l = new Listing_Standard();
		l.Begin(rect);
		Text.Font = GameFont.Medium;
		l.Label("TC_ArrivalTiming".Translate());
		Text.Font = GameFont.Small;
		S.MtbDays = Slider(l, "TC_Mtb".Translate(S.MtbDays.ToString("0")), S.MtbDays, 1f, 120f, "TC_Mtb_Tip".Translate());
		S.GraceDays = Slider(l, "TC_Grace".Translate(S.GraceDays.ToString("0")), S.GraceDays, 0f, 60f, "TC_Grace_Tip".Translate());
		l.GapLine();
		Text.Font = GameFont.Medium;
		l.Label("TC_ArrivalPatterns".Translate());
		Text.Font = GameFont.Tiny;
		GUI.color = TexTC.Muted;
		l.Label("TC_ArrivalPatterns_Desc".Translate());
		GUI.color = Color.white;
		Text.Font = GameFont.Small;
		int total = S.Weights.Sum();
		for (int i = 0; i < ArrivalPatternExt.Count; i++)
		{
			ArrivalPattern p = (ArrivalPattern)i;
			string pct = total > 0 ? (S.Weights[i] * 100f / total).ToString("0") + "%" : "-";
			string label = p.LabelKey().Translate() + ": " + S.Weights[i] + " (" + pct + ")";
			S.Weights[i] = Mathf.RoundToInt(Slider(l, label, S.Weights[i], 0f, 10f, (p.LabelKey() + "_Tip").Translate()));
		}
		if (total == 0)
		{
			GUI.color = TexTC.WarnText;
			l.Label("TC_AllWeightsZero".Translate());
			GUI.color = Color.white;
		}
		if (Current.ProgramState == ProgramState.Playing && Prefs.DevMode)
		{
			l.Gap(10f);
			if (l.ButtonText("TC_ArriveRandomNow".Translate(), null, 0.4f))
			{
				if (!TenseiArrival.TryArrive(null, null))
				{
					Messages.Message("TC_NobodyCanArrive".Translate(), MessageTypeDefOf.RejectInput, historical: false);
				}
			}
		}
		l.End();
	}

	private static float Slider(Listing_Standard l, string label, float value, float min, float max, string tip)
	{
		Rect row = l.GetRect(28f);
		Rect labelRect = row.LeftPart(0.45f);
		Rect sliderRect = row.RightPart(0.53f);
		Widgets.Label(labelRect, label);
		TooltipHandler.TipRegion(row, tip);
		float result = Widgets.HorizontalSlider(new Rect(sliderRect.x, sliderRect.y + 6f, sliderRect.width, 16f), value, min, max, middleAlignment: true, null, null, null, 1f);
		l.Gap(2f);
		return result;
	}
}
